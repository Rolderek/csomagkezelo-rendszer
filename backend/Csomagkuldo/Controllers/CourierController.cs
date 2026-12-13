using Csomagkuldo.Data;
using Csomagkuldo.DTOs;
using Csomagkuldo.Enums;
using Csomagkuldo.Helpers;
using Csomagkuldo.Models;
using Csomagkuldo.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace Csomagkuldo.Controllers;

[Route("api/Package")]
[ApiController]
[Authorize(Roles = "Courier,Admin")]
public class CourierController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly PackageService _packageService;
    private readonly int _warehouseCapacity;

    public CourierController(AppDbContext context, PackageService packageService, IConfiguration configuration)
    {
        _context = context;
        _packageService = packageService;
        _warehouseCapacity = configuration.GetValue<int>("Warehouse:Capacity");
    }

    [HttpPut("{packageid}/startpickup")]
    public async Task<IActionResult> StartPickup(int packageid, PackageDTO dto)
    {
        var caller = await ValidateCourier(dto.CourierId);
        if (caller.Error != null)
        {
            return caller.Error;
        }

        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var result = await _packageService.GetPackageAndCourier(packageid, dto.CourierId!.Value);
        if (result.Error != null)
        {
            return NotFound(result.Error);
        }

        var operation = await GetActiveTask(result.Package!, result.Courier!, CourierTaskType.Pickup);
        if (operation.Error != null)
        {
            return operation.Error;
        }
        var task = operation.Task!;
        if (task.Status != CourierTaskStatus.Assigned || task.IsLocked ||
            result.Package!.CurrentStatus != PackageStatus.AssignedForPickup)
        {
            return Conflict("Csak a még meg nem kezdett felvétel indítható.");
        }

        DateTime now = DateTime.UtcNow;
        if (!BookingRules.CanPickup(result.Package!.PickupDate, now))
        {
            return Conflict("A futár legkorábban a tervezett felvételi napon indulhat el.");
        }

        task.Status = CourierTaskStatus.InProgress;
        task.IsLocked = true;
        task.StartedAt = now;
        task.StartedByUserId = caller.UserId;
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        return Ok("A felvételi feladat megkezdve.");
    }

    [HttpPut("{packageid}/pickuppackage")]
    public async Task<IActionResult> Pickup(int packageid, PackageDTO dto)
    {
        var caller = await ValidateCourier(dto.CourierId);
        if (caller.Error != null)
        {
            return caller.Error;
        }

        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var result = await _packageService.GetPackageAndCourier(packageid, dto.CourierId!.Value);
        if (result.Error != null)
        {
            return NotFound(result.Error);
        }

        var package = result.Package!;
        var operation = await GetActiveTask(package, result.Courier!, CourierTaskType.Pickup);
        if (operation.Error != null)
        {
            return operation.Error;
        }
        if (operation.Task!.Status != CourierTaskStatus.InProgress || !operation.Task.IsLocked ||
            package.CurrentStatus != PackageStatus.AssignedForPickup)
        {
            return Conflict("Előbb kezdd meg a felvételi feladatot; a már felvett csomag nem vehető fel ismét.");
        }

        DateTime now = DateTime.UtcNow;
        if (!BookingRules.CanPickup(package.PickupDate, now))
        {
            return Conflict("A csomag legkorábban a tervezett felvételi napon vehető fel.");
        }

        _packageService.SetPackageStatus(package, PackageStatus.InTransitToWarehouse, result.Courier!.Id,
            now, caller.UserId, "A futár átvette a csomagot a feladótól.");
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        return Ok("Csomag sikeresen felvéve!");
    }

    [HttpPut("{packageid}/failpickup")]
    public async Task<IActionResult> FailPickup(int packageid, PackageDTO dto)
    {
        var caller = await ValidateCourier(dto.CourierId);
        if (caller.Error != null)
        {
            return caller.Error;
        }
        if (string.IsNullOrWhiteSpace(dto.Reason) || dto.Reason.Trim().Length > 300)
        {
            return BadRequest("Add meg a sikertelenség okát, legfeljebb 300 karakterben!");
        }

        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var result = await _packageService.GetPackageAndCourier(packageid, dto.CourierId!.Value);
        if (result.Error != null)
        {
            return NotFound(result.Error);
        }

        var package = result.Package!;
        var operation = await GetActiveTask(package, result.Courier!, CourierTaskType.Pickup);
        if (operation.Error != null)
        {
            return operation.Error;
        }
        var task = operation.Task!;
        if (task.Status != CourierTaskStatus.InProgress || !task.IsLocked ||
            package.CurrentStatus != PackageStatus.AssignedForPickup)
        {
            return Conflict("Csak megkezdett, még át nem vett felvételi kísérlet jelölhető sikertelennek.");
        }

        DateTime now = DateTime.UtcNow;
        task.Status = CourierTaskStatus.Completed;
        task.Result = CourierTaskResult.Failed;
        task.CompletedAt = now;
        task.FailureReason = dto.Reason.Trim();
        package.CourierId = null;
        _packageService.SetPackageStatus(package, PackageStatus.PreBooked, result.Courier!.Id, now,
            caller.UserId, "A felvételi kísérlet sikertelen volt; a csomag új kiosztásra vár.");
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        return Ok("A sikertelen felvételt rögzítettük; a csomag újra kiosztható.");
    }

    [HttpGet("{courierid}/pickuptasks")]
    [ProducesResponseType(typeof(List<CourierTaskDTO>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCourirerPickUpTasks(int courierId)
    {
        var caller = await ValidateCourier(courierId);
        if (caller.Error != null)
        {
            return caller.Error;
        }
        var courier = await _context.Users.FindAsync(courierId);
        if (courier == null)
        {
            return NotFound("Futár nem található!");
        }
        if (courier.Role != UserRole.Courier)
        {
            return BadRequest("A felhasználó nem futár.");
        }

        var tasks = _context.CourierTasks.AsNoTracking().Where(task =>
            task.CourierId == courierId && task.Package.CourierId == courierId && !task.Package.IsArchived &&
            task.TaskType == CourierTaskType.Pickup && task.Status != CourierTaskStatus.Completed &&
            (task.Package.CurrentStatus == PackageStatus.AssignedForPickup ||
             task.Package.CurrentStatus == PackageStatus.InTransitToWarehouse));
        return Ok(await GetCourierTaskList(tasks));
    }

    [HttpGet("{courierid}/deliverytasks")]
    [ProducesResponseType(typeof(List<CourierTaskDTO>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCourirerDeiveryTasks(int courierId)
    {
        var caller = await ValidateCourier(courierId);
        if (caller.Error != null)
        {
            return caller.Error;
        }
        var courier = await _context.Users.FindAsync(courierId);
        if (courier == null)
        {
            return NotFound("Futár nem található!");
        }
        if (courier.Role != UserRole.Courier)
        {
            return BadRequest("A felhasználó nem futár.");
        }

        var tasks = _context.CourierTasks.AsNoTracking().Where(task =>
            task.CourierId == courierId && task.Package.CourierId == courierId && !task.Package.IsArchived &&
            task.TaskType == CourierTaskType.Delivery && task.Status != CourierTaskStatus.Completed &&
            (task.Package.CurrentStatus == PackageStatus.AssignedForDelivery ||
             task.Package.CurrentStatus == PackageStatus.OutForDelivery ||
             task.Package.CurrentStatus == PackageStatus.FailedDelivery ||
             task.Package.CurrentStatus == PackageStatus.InTransitToWarehouse));
        return Ok(await GetCourierTaskList(tasks));
    }

    [HttpPut("{packageid}/startdelivery")]
    public async Task<IActionResult> StartDelivery(int packageid, PackageDTO dto)
    {
        var caller = await ValidateCourier(dto.CourierId);
        if (caller.Error != null)
        {
            return caller.Error;
        }
        if (_warehouseCapacity <= 0)
        {
            return Problem("A raktár kapacitása nincs megfelelően beállítva.");
        }

        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var result = await _packageService.GetPackageAndCourier(packageid, dto.CourierId!.Value);
        if (result.Error != null)
        {
            return NotFound(result.Error);
        }
        var package = result.Package!;
        var operation = await GetActiveTask(package, result.Courier!, CourierTaskType.Delivery);
        if (operation.Error != null)
        {
            return operation.Error;
        }
        var task = operation.Task!;
        if (task.Status != CourierTaskStatus.Assigned || task.IsLocked ||
            package.CurrentStatus != PackageStatus.AssignedForDelivery)
        {
            return Conflict("Csak a még meg nem kezdett kiszállítás indítható.");
        }

        var sizes = await _context.Packages.AsNoTracking().Where(item => item.Id != packageid && !item.IsArchived &&
            (item.CurrentStatus == PackageStatus.AtWarehouse || item.CurrentStatus == PackageStatus.AssignedForDelivery))
            .Select(item => item.Size).ToListAsync();
        int? usedSpace = PackageSizeHelper.GetTotalSpace(sizes);
        if (usedSpace == null || PackageSizeHelper.GetSpace(package.Size) == 0)
        {
            return Conflict("A raktári készletben ismeretlen csomagméret található.");
        }

        DateTime now = DateTime.UtcNow;
        task.Status = CourierTaskStatus.InProgress;
        task.IsLocked = true;
        task.StartedAt = now;
        task.StartedByUserId = caller.UserId;
        _packageService.SetPackageStatus(package, PackageStatus.OutForDelivery, result.Courier!.Id, now,
            caller.UserId, "A futár elindult a címzetthez.");
        _context.WarehouseLogs.Add(new WarehouseLog
        {
            Date = now, PackageCount = sizes.Count, UsedCapacity = usedSpace.Value, Capacity = _warehouseCapacity
        });
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        return Ok("A kiszállítás megkezdve.");
    }

    [HttpPut("{packageid}/faildelivery")]
    public async Task<IActionResult> FailDelivery(int packageid, PackageDTO dto)
    {
        var caller = await ValidateCourier(dto.CourierId);
        if (caller.Error != null)
        {
            return caller.Error;
        }
        if (string.IsNullOrWhiteSpace(dto.Reason) || dto.Reason.Trim().Length > 300)
        {
            return BadRequest("Add meg a sikertelenség okát, legfeljebb 300 karakterben!");
        }

        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var result = await _packageService.GetPackageAndCourier(packageid, dto.CourierId!.Value);
        if (result.Error != null)
        {
            return NotFound(result.Error);
        }
        var package = result.Package!;
        var operation = await GetActiveTask(package, result.Courier!, CourierTaskType.Delivery);
        if (operation.Error != null)
        {
            return operation.Error;
        }
        var task = operation.Task!;
        if (task.Status != CourierTaskStatus.InProgress || !task.IsLocked ||
            package.CurrentStatus != PackageStatus.OutForDelivery || package.IsPaid)
        {
            return Conflict("Csak folyamatban lévő, még ki nem fizetett kézbesítés jelölhető sikertelennek.");
        }

        task.Result = CourierTaskResult.Failed;
        task.FailureReason = dto.Reason.Trim();
        _packageService.SetPackageStatus(package, PackageStatus.FailedDelivery, result.Courier!.Id,
            DateTime.UtcNow, caller.UserId, "A kézbesítési kísérlet sikertelen volt.");
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        return Ok("A sikertelen kézbesítést rögzítettük; a csomag a futárnál marad a visszaszállításig.");
    }

    [HttpPut("{packageid}/startreturn")]
    public async Task<IActionResult> StartReturn(int packageid, PackageDTO dto)
    {
        var caller = await ValidateCourier(dto.CourierId);
        if (caller.Error != null)
        {
            return caller.Error;
        }

        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var result = await _packageService.GetPackageAndCourier(packageid, dto.CourierId!.Value);
        if (result.Error != null)
        {
            return NotFound(result.Error);
        }
        var package = result.Package!;
        var operation = await GetActiveTask(package, result.Courier!, CourierTaskType.Delivery);
        if (operation.Error != null)
        {
            return operation.Error;
        }
        var task = operation.Task!;
        if (task.Status != CourierTaskStatus.InProgress || !task.IsLocked || task.Result != CourierTaskResult.Failed ||
            package.CurrentStatus != PackageStatus.FailedDelivery || package.IsPaid)
        {
            return Conflict("Csak sikertelen kézbesítés után indítható visszaszállítás ugyanazzal a futárral.");
        }

        _packageService.SetPackageStatus(package, PackageStatus.InTransitToWarehouse, result.Courier!.Id,
            DateTime.UtcNow, caller.UserId, "A sikertelen kézbesítés után a csomag visszatér a raktárba.");
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        return Ok("A visszaszállítás megkezdve.");
    }

    [HttpPut("{packageid}/completedelivery")]
    public async Task<IActionResult> CompleteDelivery(int packageid, PackageDTO dto)
    {
        var caller = await ValidateCourier(dto.CourierId);
        if (caller.Error != null)
        {
            return caller.Error;
        }
        if (dto.IsPaid != true)
        {
            return BadRequest("A kézbesítés csak a szállítási díj átvétele után rögzíthető.");
        }

        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var result = await _packageService.GetPackageAndCourier(packageid, dto.CourierId!.Value);
        if (result.Error != null)
        {
            return NotFound(result.Error);
        }
        var package = result.Package!;
        var operation = await GetActiveTask(package, result.Courier!, CourierTaskType.Delivery);
        if (operation.Error != null)
        {
            return operation.Error;
        }
        var task = operation.Task!;
        if (task.Status != CourierTaskStatus.InProgress || !task.IsLocked || task.Result == CourierTaskResult.Failed ||
            package.CurrentStatus != PackageStatus.OutForDelivery)
        {
            return Conflict("Csak a futár megkezdett, sikeresen végrehajtott kiszállítása zárható le.");
        }
        if (package.ShippingCost == null || package.IsPaid)
        {
            return Conflict("A csomag díjadata hiányzik, vagy a fizetést már rögzítették.");
        }

        DateTime now = DateTime.UtcNow;
        task.Status = CourierTaskStatus.Completed;
        task.Result = CourierTaskResult.Succeeded;
        task.CompletedAt = now;
        package.IsPaid = true;
        package.CourierId = null;
        _packageService.SetPackageStatus(package, PackageStatus.Delivered, result.Courier!.Id, now,
            caller.UserId, "A címzett átvette a csomagot és rendezte a szállítási díjat.");
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        return Ok("A csomagot kézbesítettük, a szállítási díj átvételét rögzítettük.");
    }

    private async Task<(int? UserId, IActionResult? Error)> ValidateCourier(int? courierId)
    {
        int? userId = await _packageService.GetCurrentUserId(User);
        if (userId == null)
        {
            return (null, Unauthorized("A bejelentkezés érvénytelen. Jelentkezz be újra!"));
        }
        if (courierId == null || courierId <= 0)
        {
            return (userId, BadRequest("Adj meg egy érvényes futárazonosítót!"));
        }
        if (!User.IsInRole("Admin") && userId != courierId)
        {
            return (userId, Forbid());
        }
        return (userId, null);
    }

    private async Task<(CourierTask? Task, IActionResult? Error)> GetActiveTask(
        Package package, User courier, CourierTaskType type)
    {
        if (package.IsArchived)
        {
            return (null, Conflict("Archivált csomagon nem végezhető futárművelet."));
        }
        if (courier.Role != UserRole.Courier || !courier.IsActive)
        {
            return (null, BadRequest("Csak aktív futár feladata kezelhető."));
        }
        var tasks = await _context.CourierTasks.Where(task =>
            task.PackageId == package.Id && task.Status != CourierTaskStatus.Completed).ToListAsync();
        if (tasks.Count == 0)
        {
            return (null, NotFound("Nincs aktív futárfeladat."));
        }
        if (tasks.Count != 1)
        {
            return (null, Conflict("A csomaghoz több aktív feladat tartozik."));
        }
        var courierTask = tasks[0];
        if (courierTask.CourierId != courier.Id || package.CourierId != courier.Id || courierTask.TaskType != type)
        {
            return (null, Conflict("A csomag és a futárfeladat adatai nem egyeznek."));
        }
        return (courierTask, null);
    }

    private Task<List<CourierTaskDTO>> GetCourierTaskList(IQueryable<CourierTask> tasks)
    {
        return tasks.OrderBy(task => task.AssignmentTime).ThenBy(task => task.Id).Select(task => new CourierTaskDTO
        {
            Id = task.Id, CourierId = task.CourierId, PackageId = task.PackageId,
            TaskType = task.TaskType, Status = task.Status, IsLocked = task.IsLocked,
            AssignmentTime = DateTime.SpecifyKind(task.AssignmentTime, DateTimeKind.Utc),
            StartedAt = task.StartedAt == null ? null : DateTime.SpecifyKind(task.StartedAt.Value, DateTimeKind.Utc),
            CompletedAt = task.CompletedAt == null ? null : DateTime.SpecifyKind(task.CompletedAt.Value, DateTimeKind.Utc),
            Result = task.Result, FailureReason = task.FailureReason,
            Package = new PackageDTO
            {
                Id = task.PackageId, TrackingNumber = task.Package.TrackingNumber,
                SenderName = task.Package.SenderName, SenderAddress = task.Package.SenderAddress,
                SenderPhoneNumber = task.Package.SenderPhoneNumber,
                RecipientName = task.Package.RecipientName, RecipientAddress = task.Package.RecipientAddress,
                RecipientPhoneNumber = task.Package.RecipientPhoneNumber,
                Size = task.Package.Size, Weight = task.Package.Weight,
                CurrentStatus = task.Package.CurrentStatus,
                PickupDate = task.Package.PickupDate, PickupSlot = task.Package.PickupSlot,
                ShippingCost = task.Package.ShippingCost, IsPaid = task.Package.IsPaid
            }
        }).ToListAsync();
    }
}
