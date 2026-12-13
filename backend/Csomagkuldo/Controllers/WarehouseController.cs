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
using Microsoft.Data.SqlClient;

namespace Csomagkuldo.Controllers;

[Route("api/Package")]
[ApiController]
public class WarehouseController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly PackageService _packageService;
    private readonly int _warehouseCapacity;

    public WarehouseController(AppDbContext context, PackageService packageService, IConfiguration configuration)
    {
        _context = context;
        _packageService = packageService;
        _warehouseCapacity = configuration.GetValue<int>("Warehouse:Capacity");
    }

    [Authorize(Roles = "WarehouseOperator,Admin")]
    [HttpGet("unassignedPrebooked")]
    public async Task<IActionResult> GetUnassignedPrebookedPackages()
    {
        var packages = _context.Packages.AsNoTracking()
            .Where(package => !package.IsArchived && package.CurrentStatus == PackageStatus.PreBooked && package.CourierId == null &&
                !package.CourierTasks.Any(task => task.Status != CourierTaskStatus.Completed));
        var result = await GetWarehousePackageList(packages);
        return Ok(result);
    }

    [Authorize(Roles = "WarehouseOperator,Admin")]
    [HttpGet("warehouse")]
    public async Task<IActionResult> GetWarehousePackages()
    {
        var packages = _context.Packages.AsNoTracking()
            .Where(package => !package.IsArchived &&
                (package.CurrentStatus == PackageStatus.AtWarehouse || package.CurrentStatus == PackageStatus.AssignedForDelivery));
        var result = await GetWarehousePackageList(packages);
        return Ok(result);
    }

    [Authorize(Roles = "WarehouseOperator,Admin")]
    [HttpGet("unassignedWarehouse")]
    public async Task<IActionResult> GetUnassignedWarehousePackages()
    {
        var packages = _context.Packages.AsNoTracking()
            .Where(package => !package.IsArchived && package.CurrentStatus == PackageStatus.AtWarehouse && package.CourierId == null &&
                !package.CourierTasks.Any(task => task.Status != CourierTaskStatus.Completed));
        var result = await GetWarehousePackageList(packages);
        return Ok(result);
    }

    [Authorize(Roles = "WarehouseOperator,Admin")]
    [HttpGet("assigned")]
    [ProducesResponseType(typeof(List<PackageDTO>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAssignedPackages()
    {
        var packages = _context.Packages.AsNoTracking()
            .Where(package => !package.IsArchived && package.CourierId != null &&
                (package.CurrentStatus == PackageStatus.AssignedForPickup ||
                 package.CurrentStatus == PackageStatus.InTransitToWarehouse ||
                 package.CurrentStatus == PackageStatus.AssignedForDelivery ||
                 package.CurrentStatus == PackageStatus.OutForDelivery ||
                 package.CurrentStatus == PackageStatus.FailedDelivery));
        return Ok(await GetWarehousePackageList(packages));
    }

    [Authorize(Roles = "WarehouseOperator,Admin")]
    [HttpPut("{packageid}/assignforpickup")]
    public async Task<IActionResult> AssignCourierToPackage(int packageid, [FromBody] PackageDTO courierdto)
    {
        int? currentUserId = await _packageService.GetCurrentUserId(User);
        if (currentUserId == null)
        {
            return Unauthorized("A bejelentkezés érvénytelen. Jelentkezz be újra!");
        }

        if (courierdto.CourierId == null)
        {
            return BadRequest("Adj meg egy érvényes futárazonosítót!");
        }
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var result = await _packageService.GetPackageAndCourier(packageid, courierdto.CourierId.Value);
        if (result.Error != null)
        {
            return NotFound(result.Error);
        }

        var package = result.Package!;
        var courier = result.Courier!;
        if (package.IsArchived)
        {
            return Conflict("Archivált csomag nem osztható ki.");
        }
        if (courier.Role != UserRole.Courier)
        {
            return BadRequest("A kiválasztott felhasználó nem futár!");
        }
        if (!courier.IsActive)
        {
            return BadRequest("Inaktív futárhoz nem rendelhető új feladat!");
        }

        var activeTask = await _context.CourierTasks.FirstOrDefaultAsync(task =>
            task.PackageId == packageid && task.Status != CourierTaskStatus.Completed);

        if (activeTask != null)
        {
            if (activeTask.IsLocked && !User.IsInRole("Admin"))
            {
                return Conflict("A megkezdett feladat futárját a raktáros nem módosíthatja.");
            }
            return Conflict("A csomaghoz már tartozik aktív futárfeladat.");
        }

        if (package.CurrentStatus != PackageStatus.PreBooked || package.CourierId != null)
        {
            return Conflict("Csak kiosztatlan, előjegyzett csomag rendelhető felvételre.");
        }

        string? capacityError = await CourierCapacityHelper.GetAssignmentError(_context, courier.Id, package.Size);

        if (capacityError != null)
        {
            return Conflict(capacityError);
        }

        DateTime now = DateTime.UtcNow;

        _packageService.AssignPackage(package, courier.Id, CourierTaskType.Pickup, now, currentUserId);

        await _context.SaveChangesAsync();

        await transaction.CommitAsync();

        return Ok("A futárt sikeresen hozzárendeltük a csomag felvételéhez.");
    }

    [Authorize(Roles = "WarehouseOperator,Admin")]
    [HttpPut("{packageid}/reassigncourier")]
    public async Task<IActionResult> ReassignCourier(int packageid, [FromBody] PackageDTO dto)
    {
        int? currentUserId = await _packageService.GetCurrentUserId(User);
        if (currentUserId == null)
        {
            return Unauthorized("A bejelentkezés érvénytelen. Jelentkezz be újra!");
        }

        if (dto.CourierId == null)
        {
            return BadRequest("Adj meg egy érvényes futárazonosítót!");
        }
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var result = await _packageService.GetPackageAndCourier(packageid, dto.CourierId.Value);
        if (result.Error != null)
        {
            return NotFound(result.Error);
        }

        var package = result.Package!;
        var courier = result.Courier!;

        if (package.IsArchived)
        {
            return Conflict("Archivált csomag futárja nem módosítható.");
        }
        if (courier.Role != UserRole.Courier || !courier.IsActive)
        {
            return BadRequest("Csak aktív futár választható!");
        }

        var tasks = await _context.CourierTasks
            .Where(task => task.PackageId == packageid && task.Status != CourierTaskStatus.Completed).ToListAsync();

        if (tasks.Count == 0)
        {
            return NotFound("Nincs átrendelhető feladat.");
        }
        if (tasks.Count != 1)
        {
            return Conflict("A csomaghoz több aktív feladat tartozik.");
        }

        var courierTask = tasks[0];

        if (courierTask.IsLocked || courierTask.Status != CourierTaskStatus.Assigned)
        {
            return Conflict("A megkezdett feladat ezen a végponton már nem rendelhető át.");
        }

        bool pickup = courierTask.TaskType == CourierTaskType.Pickup && package.CurrentStatus == PackageStatus.AssignedForPickup;
        bool delivery = courierTask.TaskType == CourierTaskType.Delivery && package.CurrentStatus == PackageStatus.AssignedForDelivery;

        if ((!pickup && !delivery) || package.CourierId != courierTask.CourierId)
        {
            return Conflict("A csomag és a futárfeladat adatai nem egyeznek.");
        }

        if (courierTask.CourierId == courier.Id)
        {
            return Conflict("A csomag már ehhez a futárhoz tartozik.");
        }

        string? capacityError = await CourierCapacityHelper.GetAssignmentError(_context, courier.Id, package.Size);

        if (capacityError != null)
        {
            return Conflict(capacityError);
        }

        DateTime now = DateTime.UtcNow;
        courierTask.CourierId = courier.Id;
        courierTask.AssignmentTime = now;
        package.CourierId = courier.Id;
        _packageService.SetPackageStatus(package, package.CurrentStatus, courier.Id, now, currentUserId);

        await _context.SaveChangesAsync();

        await transaction.CommitAsync();

        return Ok("A futárt sikeresen módosítottuk.");
    }

    [Authorize(Roles = "Admin,WarehouseOperator")]
    [HttpPut("{packageid}/receivetowarehouse")]
    public async Task<IActionResult> ReceiveToWarehouse(int packageid, [FromBody] PackageDTO dto)
    {
        int? currentUserId = await _packageService.GetCurrentUserId(User);
        if (currentUserId == null)
        {
            return Unauthorized("A bejelentkezés érvénytelen. Jelentkezz be újra!");
        }

        if (dto.CourierId == null)
        {
            return BadRequest("Adj meg egy érvényes futárazonosítót!");
        }
        if (_warehouseCapacity <= 0)
        {
            return Problem("A raktár kapacitása nincs megfelelően beállítva.");
        }
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var result = await _packageService.GetPackageAndCourier(packageid, dto.CourierId.Value);
        if (result.Error != null)
        {
            return NotFound(result.Error);
        }

        var package = result.Package!;
        var courier = result.Courier!;

        if (package.IsArchived)
        {
            return Conflict("Archivált csomag nem vételezhető be.");
        }
        var tasks = await _context.CourierTasks.Where(task =>
            task.PackageId == packageid && task.Status != CourierTaskStatus.Completed).ToListAsync();
        if (tasks.Count == 0)
        {
            return NotFound("A folyamatban lévő beszállítási feladat nem található!");
        }
        if (tasks.Count != 1)
        {
            return Conflict("A csomaghoz több aktív feladat tartozik.");
        }
        var courierTask = tasks[0];
        bool pickup = courierTask.TaskType == CourierTaskType.Pickup && courierTask.Result == null;
        bool returned = courierTask.TaskType == CourierTaskType.Delivery && courierTask.Result == CourierTaskResult.Failed;
        if ((!pickup && !returned) || courierTask.Status != CourierTaskStatus.InProgress || !courierTask.IsLocked ||
            courierTask.CourierId != courier.Id || package.CurrentStatus != PackageStatus.InTransitToWarehouse ||
            package.CourierId != courier.Id)
        {
            return Conflict("Csak az adott futár raktárba tartó felvétele vagy sikertelen kézbesítése vételezhető be.");
        }
        if (returned && package.IsPaid)
        {
            return Conflict("Kifizetett csomag nem vételezhető vissza sikertelen kézbesítésként.");
        }

        var sizes = await _context.Packages.AsNoTracking()
            .Where(storedPackage => !storedPackage.IsArchived &&
                (storedPackage.CurrentStatus == PackageStatus.AtWarehouse || storedPackage.CurrentStatus == PackageStatus.AssignedForDelivery))
            .Select(storedPackage => storedPackage.Size).ToListAsync();

        int usedCapacity = PackageSizeHelper.GetSpace(package.Size);

        if (usedCapacity == 0)
        {
            return Conflict("A beérkező csomag mérete nem S, M vagy L.");
        }

        int? warehouseSpace = PackageSizeHelper.GetTotalSpace(sizes);
        if (warehouseSpace == null)
        {
            return Conflict("A raktárban ismeretlen méretű csomag található. Előbb javítani kell az adatát.");
        }
        usedCapacity += warehouseSpace.Value;

        if (usedCapacity > _warehouseCapacity)
        {
            return Conflict("Nincs elegendő hely a raktárban.");
        }

        DateTime now = DateTime.UtcNow;
        courierTask.Status = CourierTaskStatus.Completed;
        courierTask.IsLocked = true;
        courierTask.Result = returned ? CourierTaskResult.Failed : CourierTaskResult.Succeeded;
        courierTask.CompletedAt = now;
        package.CourierId = null;

        string description = returned
            ? "A sikertelen kézbesítés után visszaérkezett csomagot a raktár bevételezte."
            : "A raktár bevételezte a csomagot.";
        _packageService.SetPackageStatus(package, PackageStatus.AtWarehouse, courier.Id, now, currentUserId, description);
        _context.WarehouseLogs.Add(new WarehouseLog
        {
            Date = now, PackageCount = sizes.Count + 1,
            UsedCapacity = usedCapacity, Capacity = _warehouseCapacity
        });

        await _context.SaveChangesAsync();

        await transaction.CommitAsync();

        return Ok("Csomag a raktárba került!");
    }

    [Authorize(Roles = "WarehouseOperator,Admin")]
    [HttpPut("{packageid}/assignfordelivery")]
    public async Task<IActionResult> Delivery(int packageid, [FromBody] PackageDTO dto)
    {
        int? currentUserId = await _packageService.GetCurrentUserId(User);
        if (currentUserId == null)
        {
            return Unauthorized("A bejelentkezés érvénytelen. Jelentkezz be újra!");
        }

        if (dto.CourierId == null)
        {
            return BadRequest("Adj meg egy érvényes futárazonosítót!");
        }
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var result = await _packageService.GetPackageAndCourier(packageid, dto.CourierId.Value);
        if (result.Error != null)
        {
            return NotFound(result.Error);
        }

        var package = result.Package!;
        var courier = result.Courier!;
        if (package.IsArchived)
        {
            return Conflict("Archivált csomag nem osztható ki.");
        }
        if (courier.Role != UserRole.Courier)
        {
            return BadRequest("A kiválasztott felhasználó nem futár!");
        }
        if (!courier.IsActive)
        {
            return BadRequest("Inaktív futárhoz nem rendelhető új feladat!");
        }

        var activeTask = await _context.CourierTasks.FirstOrDefaultAsync(task =>
            task.PackageId == packageid && task.Status != CourierTaskStatus.Completed);
        if (activeTask != null)
        {
            if (activeTask.IsLocked && !User.IsInRole("Admin"))
            {
                return Conflict("A megkezdett feladat futárját a raktáros nem módosíthatja.");
            }
            return Conflict("A csomaghoz már tartozik aktív futárfeladat.");
        }
        if (package.CurrentStatus != PackageStatus.AtWarehouse || package.CourierId != null)
        {
            return Conflict("Csak kiosztatlan, raktárban lévő csomag rendelhető kiszállításra.");
        }
        string? capacityError = await CourierCapacityHelper.GetAssignmentError(_context, courier.Id, package.Size);
        if (capacityError != null)
        {
            return Conflict(capacityError);
        }

        DateTime now = DateTime.UtcNow;
        _packageService.AssignPackage(package, courier.Id, CourierTaskType.Delivery, now, currentUserId);

        await _context.SaveChangesAsync();

        await transaction.CommitAsync();

        return Ok("A futárt sikeresen hozzárendeltük a csomag kiszállításához.");
    }

    [Authorize(Roles = "WarehouseOperator,Admin")]
    [HttpPost("autoassignfordelivery")]
    [ProducesResponseType(typeof(DeliveryAssignmentResultDTO), StatusCodes.Status200OK)]
    public async Task<IActionResult> AssignDeliveriesAutomatically()
    {
        int? currentUserId = await _packageService.GetCurrentUserId(User);
        if (currentUserId == null)
        {
            return Unauthorized("A bejelentkezés érvénytelen. Jelentkezz be újra!");
        }

        for (int attempt = 0; attempt < 3; attempt++)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            try
            {
                var packages = await _context.Packages
                    .Where(package => !package.IsArchived && package.CurrentStatus == PackageStatus.AtWarehouse && package.CourierId == null &&
                        !package.CourierTasks.Any(task => task.Status != CourierTaskStatus.Completed))
                    .OrderBy(package => package.CreatedAt).ThenBy(package => package.Id).ToListAsync();
                var cars = await _context.CourierCars.AsNoTracking()
                    .Where(car => car.IsActive && car.Courier != null && car.Courier.IsActive && car.Courier.Role == UserRole.Courier)
                    .OrderBy(car => car.Id).ToListAsync();
                var result = new DeliveryAssignmentResultDTO();

                foreach (var car in cars)
                {
                    int courierId = car.CourierId!.Value;
                    int? usedSpace = await CourierCapacityHelper.GetUsedSpace(_context, courierId);

                    if (usedSpace == null)
                    {
                        continue;
                    }
                    int freeSpace = car.Capacity - usedSpace.Value;

                    if (freeSpace <= 0)
                    {
                        continue;
                    }

                    foreach (var package in packages)
                    {
                        if (package.CourierId != null)
                        {
                            continue;
                        }
                        int requiredSpace = PackageSizeHelper.GetSpace(package.Size);
                        if (requiredSpace == 0 || requiredSpace > freeSpace)
                        {
                            continue;
                        }

                        DateTime now = DateTime.UtcNow;
                        _packageService.AssignPackage(package, courierId, CourierTaskType.Delivery, now,
                            currentUserId);

                        await _context.SaveChangesAsync();

                        freeSpace -= requiredSpace;
                        result.Assigned.Add(new PackageDTO
                        {
                            Id = package.Id, TrackingNumber = package.TrackingNumber, CourierId = courierId
                        });
                        if (freeSpace == 0)
                        {
                            break;
                        }
                    }
                }

                foreach (var package in packages.Where(package => package.CourierId == null))
                {
                    result.Unassigned.Add(new PackageDTO
                    {
                        Id = package.Id, TrackingNumber = package.TrackingNumber,
                        Reason = PackageSizeHelper.GetSpace(package.Size) == 0
                            ? "A csomag mérete nem S, M vagy L."
                            : "Nincs megfelelő autóval és elegendő szabad hellyel rendelkező aktív futár."
                    });
                }

                await transaction.CommitAsync();

                return Ok(result);
            }
            catch (Exception exception) when (exception.GetBaseException() is SqlException sql && sql.Number == 1205)
            {
                _context.ChangeTracker.Clear();
            }
        }
        return Conflict("A kiosztás másik művelettel ütközött. Frissítsd a listát és próbáld újra!");
    }

    private Task<List<PackageDTO>> GetWarehousePackageList(IQueryable<Package> packages)
    {
        return packages.OrderBy(package => package.CreatedAt).ThenBy(package => package.Id)
            .Select(package => new PackageDTO
            {
                Id = package.Id,
                TrackingNumber = package.TrackingNumber,
                SenderName = package.SenderName,
                SenderAddress = package.SenderAddress,
                RecipientName = package.RecipientName,
                RecipientAddress = package.RecipientAddress,
                Weight = package.Weight,
                Size = package.Size,
                CurrentStatus = package.CurrentStatus,
                CourierId = package.CourierId,
                CanReassign = package.CourierId != null &&
                    package.CourierTasks.Count(task => task.Status != CourierTaskStatus.Completed) == 1 &&
                    package.CourierTasks.Any(task => task.CourierId == package.CourierId &&
                        task.Status == CourierTaskStatus.Assigned && !task.IsLocked &&
                        ((task.TaskType == CourierTaskType.Pickup && package.CurrentStatus == PackageStatus.AssignedForPickup) ||
                         (task.TaskType == CourierTaskType.Delivery && package.CurrentStatus == PackageStatus.AssignedForDelivery))),
                CanReceive = package.CurrentStatus == PackageStatus.InTransitToWarehouse && package.CourierId != null &&
                    package.CourierTasks.Count(task => task.Status != CourierTaskStatus.Completed) == 1 &&
                    package.CourierTasks.Any(task => task.CourierId == package.CourierId && task.IsLocked &&
                        task.Status == CourierTaskStatus.InProgress &&
                        ((task.TaskType == CourierTaskType.Pickup && task.Result == null) ||
                         (task.TaskType == CourierTaskType.Delivery && task.Result == CourierTaskResult.Failed))),
                ShippingCost = package.ShippingCost,
                IsPaid = package.IsPaid,
                PickupDate = package.PickupDate,
                PickupSlot = package.PickupSlot,
                CreatedAt = DateTime.SpecifyKind(package.CreatedAt, DateTimeKind.Utc)
            }).ToListAsync();
    }
}
