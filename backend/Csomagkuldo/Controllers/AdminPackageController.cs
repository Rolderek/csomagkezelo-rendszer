using System.Data;
using Csomagkuldo.Data;
using Csomagkuldo.DTOs;
using Csomagkuldo.Enums;
using Csomagkuldo.Helpers;
using Csomagkuldo.Models;
using Csomagkuldo.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Csomagkuldo.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Admin")]
public class AdminPackageController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly PackageService _packageService;
    private readonly int _warehouseCapacity;

    public AdminPackageController(AppDbContext context, PackageService packageService, IConfiguration configuration)
    {
        _context = context;
        _packageService = packageService;
        _warehouseCapacity = configuration.GetValue<int>("Warehouse:Capacity");
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(bool includeArchived = false)
    {
        var query = _context.Packages.AsNoTracking();
        if (!includeArchived)
        {
            query = query.Where(package => !package.IsArchived);
        }
        var packages = await query.OrderByDescending(package => package.CreatedAt)
            .ThenByDescending(package => package.Id).ToListAsync();
        return Ok(packages.Select(ToDto));
    }

    [HttpGet("{id:int}/history")]
    public async Task<IActionResult> GetHistory(int id)
    {
        if (!await _context.Packages.AnyAsync(package => package.Id == id))
        {
            return NotFound("A csomag nem található.");
        }
        var history = await _context.PackageStatuses.AsNoTracking()
            .Where(history => history.PackageId == id)
            .OrderBy(history => history.ChangedAt).ThenBy(history => history.Id)
            .Select(history => new
            {
                history.Id,
                history.Status,
                history.ChangedAt,
                history.Description,
                history.ChangedByUserId,
                ChangedByUserName = history.ChangedByUser == null ? null : history.ChangedByUser.UserName,
                history.CourierId,
                CourierName = history.Courier == null
                    ? null : (history.Courier.FirstName + " " + history.Courier.LastName).Trim()
            }).ToListAsync();
        return Ok(history);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, PackageDTO dto)
    {
        if (!ValidatePackageData(dto))
        {
            return ValidationProblem(ModelState);
        }
        int? currentUserId = await _packageService.GetCurrentUserId(User);
        if (currentUserId == null)
        {
            return Unauthorized();
        }

        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var package = await _context.Packages.FindAsync(id);
        if (package == null)
        {
            return NotFound("A csomag nem található.");
        }
        if (package.IsArchived)
        {
            return Conflict("Archivált csomag adatai nem módosíthatók.");
        }
        if ((dto.CurrentStatus != null && dto.CurrentStatus != package.CurrentStatus) ||
            (dto.IsPaid != null && dto.IsPaid != package.IsPaid) ||
            (dto.CourierId != null && dto.CourierId != package.CourierId) ||
            (dto.ShippingCost != null && dto.ShippingCost != package.ShippingCost))
        {
            return BadRequest("Az állapot, fizetés, futár és díj csak a hozzá tartozó művelettel változtatható.");
        }
        if (dto.SenderId != null && !await _context.Users.AnyAsync(user => user.Id == dto.SenderId &&
                (user.IsActive || user.Id == package.SenderId)))
        {
            return BadRequest("A megadott új feladófiók nem aktív vagy nem található.");
        }
        var recipient = await _packageService.FindRecipient(dto.RecipientEmail!, dto.RecipientAddress!, package);
        if (recipient.Error != null)
        {
            return BadRequest(recipient.Error);
        }

        bool sizeChanged = package.Size != dto.Size;
        if (sizeChanged)
        {
            string? capacityError = await GetSizeChangeError(package, dto.Size!);
            if (capacityError != null)
            {
                return Conflict(capacityError);
            }
        }

        if (!package.IsPaid && (sizeChanged || package.ShippingCost == null))
        {
            var fee = await _context.ShippingFees.AsNoTracking()
                .SingleOrDefaultAsync(fee => fee.MaxSize == dto.Size);
            if (fee == null)
            {
                return Conflict("A csomagmérethez nincs szállítási díj beállítva.");
            }
            package.ShippingFeeId = fee.Id;
            package.ShippingCost = dto.SenderId == null ? fee.UnregisteredPrice : fee.RegisteredPrice;
        }

        package.SenderId = dto.SenderId;
        package.RecipientId = recipient.RecipientId;
        package.SenderName = dto.SenderName!.Trim();
        package.SenderAddress = dto.SenderAddress!.Trim();
        package.SenderPhoneNumber = dto.SenderPhoneNumber!.Trim();
        package.RecipientName = dto.RecipientName!.Trim();
        package.RecipientAddress = dto.RecipientAddress!.Trim();
        package.RecipientPhoneNumber = dto.RecipientPhoneNumber!.Trim();
        package.RecipientEmail = dto.RecipientEmail!.Trim();
        package.Size = dto.Size!;
        package.Weight = dto.Weight!.Value;
        package.Value = dto.Value!.Value;
        package.PickupDate = dto.PickupDate!.Value.Date;
        package.PickupSlot = dto.PickupSlot;
        DateTime now = DateTime.UtcNow;
        AddHistory(package, currentUserId.Value, now, "Az adminisztrátor módosította a csomag adatait.");
        if (sizeChanged && IsInWarehouse(package))
        {
            await AddWarehouseLog(now);
        }

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        return Ok(ToDto(package));
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        int? currentUserId = await _packageService.GetCurrentUserId(User);
        if (currentUserId == null)
        {
            return Unauthorized();
        }
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var package = await _context.Packages.FindAsync(id);
        if (package == null)
        {
            return NotFound("A csomag nem található.");
        }
        if (package.IsArchived)
        {
            return NoContent();
        }
        if (package.CurrentStatus != PackageStatus.Delivered ||
            await _context.CourierTasks.AnyAsync(task => task.PackageId == id && task.Status != CourierTaskStatus.Completed))
        {
            return Conflict("Csak lezárt, kézbesített csomag archiválható.");
        }
        package.IsArchived = true;
        AddHistory(package, currentUserId.Value, DateTime.UtcNow, "Az adminisztrátor archiválta a csomagot.");
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        return NoContent();
    }

    [HttpPut("{id:int}/courier")]
    public async Task<IActionResult> ReassignCourier(int id, PackageDTO dto)
    {
        if (dto.CourierId == null)
        {
            return BadRequest("Válassz célfutárt!");
        }
        int? currentUserId = await _packageService.GetCurrentUserId(User);
        if (currentUserId == null)
        {
            return Unauthorized();
        }
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var package = await _context.Packages.FindAsync(id);
        var courier = await _context.Users.FindAsync(dto.CourierId.Value);
        if (package == null || courier == null)
        {
            return NotFound("A csomag vagy a célfutár nem található.");
        }
        if (package.IsArchived || package.CurrentStatus == PackageStatus.Delivered)
        {
            return Conflict("Lezárt vagy archivált csomag nem rendelhető át.");
        }
        if (!courier.IsActive || courier.Role != UserRole.Courier)
        {
            return BadRequest("A célfutár nem aktív futár.");
        }
        var tasks = await _context.CourierTasks
            .Where(task => task.PackageId == id && task.Status != CourierTaskStatus.Completed).ToListAsync();
        if (tasks.Count != 1)
        {
            return Conflict("Az átrendeléshez pontosan egy aktív feladat szükséges.");
        }
        var task = tasks[0];
        if (package.CourierId != task.CourierId)
        {
            return Conflict("A csomag és az aktív feladat futárja eltér; előbb javítani kell a hozzárendelést.");
        }
        if (task.CourierId == courier.Id)
        {
            return Ok(ToDto(package));
        }
        string? capacityError = await CourierCapacityHelper.GetAssignmentError(_context, courier.Id, package.Size);
        if (capacityError != null)
        {
            return Conflict(capacityError);
        }

        DateTime now = DateTime.UtcNow;
        if (task.Status == CourierTaskStatus.Assigned && !task.IsLocked && task.StartedAt == null)
        {
            task.CourierId = courier.Id;
            task.AssignmentTime = now;
        }
        else
        {
            bool failedDelivery = task.TaskType == CourierTaskType.Delivery &&
                (task.Result == CourierTaskResult.Failed || package.CurrentStatus == PackageStatus.FailedDelivery ||
                    package.CurrentStatus == PackageStatus.InTransitToWarehouse);
            task.Status = CourierTaskStatus.Completed;
            task.Result = CourierTaskResult.Transferred;
            task.CompletedAt = now;
            task.IsLocked = true;
            _context.CourierTasks.Add(new CourierTask
            {
                Package = package,
                CourierId = courier.Id,
                TaskType = task.TaskType,
                Status = CourierTaskStatus.InProgress,
                IsLocked = true,
                AssignmentTime = now,
                StartedAt = now,
                StartedByUserId = currentUserId,
                Result = failedDelivery ? CourierTaskResult.Failed : null,
                FailureReason = task.FailureReason
            });
        }
        package.CourierId = courier.Id;
        _packageService.SetPackageStatus(package, package.CurrentStatus, courier.Id, now, currentUserId,
            "Az adminisztrátor másik futárnak adta át a feladatot.");
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        return Ok(ToDto(package));
    }

    private async Task<string?> GetSizeChangeError(Package package, string newSize)
    {
        int required = PackageSizeHelper.GetSpace(newSize);
        var tasks = await _context.CourierTasks
            .Where(task => task.PackageId == package.Id && task.Status != CourierTaskStatus.Completed).ToListAsync();
        if (tasks.Count > 1)
        {
            return "A csomaghoz több aktív feladat tartozik; előbb javítani kell a hozzárendelést.";
        }
        if (tasks.Count == 1)
        {
            int courierId = tasks[0].CourierId;
            var car = await _context.CourierCars.AsNoTracking()
                .FirstOrDefaultAsync(car => car.CourierId == courierId && car.IsActive);
            if (car == null)
            {
                return "A futárhoz nincs aktív autó rendelve.";
            }
            var otherPackages = await _context.CourierTasks.AsNoTracking()
                .Where(task => task.CourierId == courierId && task.Status != CourierTaskStatus.Completed &&
                    task.PackageId != package.Id)
                .Select(task => new { task.PackageId, task.Package.Size }).Distinct().ToListAsync();
            int? used = PackageSizeHelper.GetTotalSpace(otherPackages.Select(item => item.Size));
            if (used == null || used.Value + required > car.Capacity)
            {
                return "Az új méret nem fér el a futár autójában.";
            }
        }
        if (IsInWarehouse(package))
        {
            var otherSizes = await _context.Packages.AsNoTracking()
                .Where(item => item.Id != package.Id && !item.IsArchived &&
                    (item.CurrentStatus == PackageStatus.AtWarehouse || item.CurrentStatus == PackageStatus.AssignedForDelivery))
                .Select(item => item.Size).ToListAsync();
            int? used = PackageSizeHelper.GetTotalSpace(otherSizes);
            if (_warehouseCapacity <= 0 || used == null || used.Value + required > _warehouseCapacity)
            {
                return "Az új méret meghaladná a raktár kapacitását.";
            }
        }
        return null;
    }

    private async Task AddWarehouseLog(DateTime now)
    {
        var packages = await _context.Packages
            .Where(package => !package.IsArchived &&
                (package.CurrentStatus == PackageStatus.AtWarehouse || package.CurrentStatus == PackageStatus.AssignedForDelivery))
            .ToListAsync();
        _context.WarehouseLogs.Add(new WarehouseLog
        {
            Date = now,
            PackageCount = packages.Count,
            UsedCapacity = PackageSizeHelper.GetTotalSpace(packages.Select(package => package.Size)),
            Capacity = _warehouseCapacity
        });
    }

    private void AddHistory(Package package, int actorId, DateTime now, string description)
    {
        _context.PackageStatuses.Add(new PackageStatusHistory
        {
            Package = package,
            CourierId = package.CourierId,
            ChangedByUserId = actorId,
            Status = package.CurrentStatus,
            ChangedAt = now,
            Description = description
        });
    }

    private static bool IsInWarehouse(Package package)
    {
        return package.CurrentStatus == PackageStatus.AtWarehouse || package.CurrentStatus == PackageStatus.AssignedForDelivery;
    }

    private bool ValidatePackageData(PackageDTO dto)
    {
        if (string.IsNullOrWhiteSpace(dto.SenderName) || string.IsNullOrWhiteSpace(dto.SenderAddress) ||
            string.IsNullOrWhiteSpace(dto.SenderPhoneNumber))
        {
            ModelState.AddModelError(nameof(dto.SenderName), "Add meg a feladó nevét, címét és telefonszámát!");
        }
        if (string.IsNullOrWhiteSpace(dto.RecipientName) || string.IsNullOrWhiteSpace(dto.RecipientAddress) ||
            string.IsNullOrWhiteSpace(dto.RecipientPhoneNumber) || string.IsNullOrWhiteSpace(dto.RecipientEmail))
        {
            ModelState.AddModelError(nameof(dto.RecipientName), "Add meg a címzett nevét, címét, telefonját és e-mail-címét!");
        }
        if (PackageSizeHelper.GetSpace(dto.Size ?? string.Empty) == 0 || dto.Weight == null || dto.Value == null ||
            dto.PickupDate == null || string.IsNullOrWhiteSpace(dto.PickupSlot))
        {
            ModelState.AddModelError(nameof(dto.Size), "Add meg a méretet, tömeget, értéket, felvételi napot és idősávot!");
        }
        return ModelState.IsValid;
    }

    private static PackageDTO ToDto(Package package)
    {
        return new PackageDTO
        {
            Id = package.Id,
            TrackingNumber = package.TrackingNumber,
            SenderId = package.SenderId,
            RecipientId = package.RecipientId,
            CreatedByUserId = package.CreatedByUserId,
            SenderName = package.SenderName,
            SenderAddress = package.SenderAddress,
            SenderPhoneNumber = package.SenderPhoneNumber,
            RecipientName = package.RecipientName,
            RecipientAddress = package.RecipientAddress,
            RecipientEmail = package.RecipientEmail,
            RecipientPhoneNumber = package.RecipientPhoneNumber,
            Value = package.Value,
            Weight = package.Weight,
            Size = package.Size,
            PickupDate = package.PickupDate,
            PickupSlot = package.PickupSlot,
            CurrentStatus = package.CurrentStatus,
            CourierId = package.CourierId,
            CreatedAt = package.CreatedAt,
            ShippingCost = package.ShippingCost,
            IsPaid = package.IsPaid,
            IsArchived = package.IsArchived,
            CanEdit = !package.IsArchived,
            CanReassign = !package.IsArchived && package.CurrentStatus != PackageStatus.Delivered && package.CourierId != null
        };
    }
}
