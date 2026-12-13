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
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Data.SqlClient;

namespace Csomagkuldo.Controllers;

[Route("api/[controller]")]
[ApiController]
public class PackageController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly PackageService _packageService;

    public PackageController(AppDbContext context, PackageService packageService)
    {
        _context = context;
        _packageService = packageService;
    }

    [AllowAnonymous]
    [HttpPost]
    public async Task<IActionResult> Create(PackageDTO dto)
    {
        if (!ValidatePackageCreation(dto)) return ValidationProblem(ModelState);
        DateTime now = DateTime.UtcNow;
        if (!BookingRules.IsValidPickupDate(DateOnly.FromDateTime(dto.PickupDate!.Value), now))
        {
            ModelState.AddModelError(nameof(dto.PickupDate),
                "A felvétel legkorábban a következő budapesti naptári napra kérhető.");
            return ValidationProblem(ModelState);
        }

        int? currentUserId = null;
        if (Request.Headers.ContainsKey("Authorization"))
        {
            var authentication = await HttpContext.AuthenticateAsync(JwtBearerDefaults.AuthenticationScheme);
            if (!authentication.Succeeded || authentication.Principal == null)
            {
                return Unauthorized("A bejelentkezés lejárt vagy érvénytelen. Jelentkezz be újra!");
            }

            currentUserId = await _packageService.GetCurrentUserId(authentication.Principal);
            if (currentUserId == null)
            {
                return Unauthorized("A bejelentkezés érvénytelen. Jelentkezz be újra!");
            }
        }

        int? senderId = currentUserId;
        if (dto.OnBehalfOfCustomer == true)
        {
            if (!User.IsInRole("WarehouseOperator") && !User.IsInRole("Admin"))
            {
                return Forbid();
            }

            senderId = dto.SenderId;
            if (senderId != null && !await _context.Users.AnyAsync(user => user.Id == senderId && user.IsActive))
            {
                return BadRequest("A kiválasztott feladó nem található vagy inaktív.");
            }
        }

        var recipient = await _packageService.FindRecipient(dto.RecipientEmail!, dto.RecipientAddress!);
        if (recipient.Error != null)
        {
            return BadRequest(recipient.Error);
        }

        for (int attempt = 0; attempt < 3; attempt++)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            try
            {
                var fee = await _context.ShippingFees.AsNoTracking().SingleOrDefaultAsync(fee => fee.MaxSize == dto.Size);
                if (fee == null) return Problem("A csomag méretéhez nincs beállítva szállítási díj.");
                int shippingCost = senderId != null ? fee.RegisteredPrice : fee.UnregisteredPrice;
                var package = new Package
                {
                    TrackingNumber = Guid.NewGuid().ToString(),
                    SenderId = senderId,
                    CreatedByUserId = currentUserId,
                    RecipientId = recipient.RecipientId,
                    SenderName = dto.SenderName!.Trim(),
                    SenderAddress = dto.SenderAddress!.Trim(),
                    SenderPhoneNumber = dto.SenderPhoneNumber!.Trim(),
                    RecipientName = dto.RecipientName!.Trim(),
                    RecipientAddress = dto.RecipientAddress!.Trim(),
                    RecipientPhoneNumber = dto.RecipientPhoneNumber!.Trim(),
                    RecipientEmail = dto.RecipientEmail!.Trim(),
                    Value = dto.Value!.Value,
                    Weight = dto.Weight!.Value,
                    Size = dto.Size!,
                    PickupDate = dto.PickupDate.Value.Date,
                    PickupSlot = dto.PickupSlot,
                    CurrentStatus = PackageStatus.PreBooked,
                    CreatedAt = now,
                    IsPaid = false,
                    ShippingFeeId = fee.Id,
                    ShippingCost = shippingCost
                };

                package.StatusHistory.Add(new PackageStatusHistory
                {
                    Status = PackageStatus.PreBooked,
                    ChangedByUserId = currentUserId,
                    ChangedAt = now
                });
                _context.Packages.Add(package);

                int? courierId = await FindAvailableCourier(package.Size);
                if (courierId != null &&
                    await CourierCapacityHelper.GetAssignmentError(_context, courierId.Value, package.Size) == null)
                {
                    DateTime assignedAt = DateTime.UtcNow;
                    _packageService.AssignPackage(package, courierId.Value, CourierTaskType.Pickup, assignedAt,
                        currentUserId);
                }

                byte[] label = PackageLabelPdf.Create(package);
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                return CreatedAtAction(nameof(Track), new { trackingNumber = package.TrackingNumber }, new PackageDTO
                {
                    TrackingNumber = package.TrackingNumber,
                    CurrentStatus = package.CurrentStatus,
                    CreatedAt = package.CreatedAt,
                    ShippingCost = shippingCost,
                    IsPaid = false,
                    LabelPdf = Convert.ToBase64String(label)
                });
            }
            catch (Exception exception) when (exception.GetBaseException() is SqlException sql && sql.Number == 1205)
            {
                _context.ChangeTracker.Clear();
            }
        }
        return Conflict("Az előjegyzés másik kiosztással ütközött. Próbáld újra!");
    }

    [AllowAnonymous]
    [HttpGet("track")]
    public async Task<IActionResult> Track([FromQuery] string trackingNumber)
    {
        if (!Guid.TryParse(trackingNumber?.Trim(), out Guid number))
        {
            return BadRequest("Adj meg egy érvényes csomagazonosítót!");
        }

        string normalizedNumber = number.ToString();
        var package = await _context.Packages.AsNoTracking()
            .Where(item => item.TrackingNumber == normalizedNumber)
            .Select(item => new { item.Id, item.TrackingNumber })
            .FirstOrDefaultAsync();
        if (package == null)
        {
            return NotFound("Ezzel az azonosítóval nem található csomag.");
        }

        var history = await _context.PackageStatuses.AsNoTracking()
            .Where(item => item.PackageId == package.Id)
            .OrderBy(item => item.ChangedAt)
            .ThenBy(item => item.Id)
            .Select(item => new PackageStatusDTO
            {
                Status = item.Status,
                Description = item.Description,
                ChangedAt = DateTime.SpecifyKind(item.ChangedAt, DateTimeKind.Utc)
            })
            .ToListAsync();
        if (history.Count == 0)
        {
            return Problem("A csomag státuszelőzménye hiányzik.");
        }

        var lastStatus = history.Last();
        return Ok(new PackageDTO
        {
            TrackingNumber = package.TrackingNumber,
            CurrentStatus = lastStatus.Status,
            ChangedAt = lastStatus.ChangedAt,
            History = history
        });
    }

    [Authorize]
    [HttpGet("mine/sent")]
    public async Task<IActionResult> GetMySentPackages([FromQuery] bool history = false)
    {
        if (!int.TryParse(User.FindFirst("id")?.Value, out int userId) || userId <= 0 ||
            !await _context.Users.AnyAsync(user => user.Id == userId))
            return Unauthorized("A bejelentkezés érvénytelen. Jelentkezz be újra!");

        var packages = _context.Packages.AsNoTracking().Where(package => package.SenderId == userId);
        var result = await GetMyPackageList(packages, history, userId);
        return Ok(result);
    }

    [Authorize]
    [HttpGet("mine/received")]
    public async Task<IActionResult> GetMyReceivedPackages([FromQuery] bool history = false)
    {
        if (!int.TryParse(User.FindFirst("id")?.Value, out int userId) || userId <= 0 ||
            !await _context.Users.AnyAsync(user => user.Id == userId))
            return Unauthorized("A bejelentkezés érvénytelen. Jelentkezz be újra!");

        var packages = _context.Packages.AsNoTracking().Where(package => package.RecipientId == userId);
        var result = await GetMyPackageList(packages, history, userId);
        return Ok(result);
    }

    [Authorize]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, PackageDTO dto)
    {
        int? userId = await _packageService.GetCurrentUserId(User);
        if (userId == null)
        {
            return Unauthorized("Jelentkezz be újra!");
        }
        if (!ValidatePackageCreation(dto))
        {
            return ValidationProblem(ModelState);
        }

        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var package = await _context.Packages.Include(item => item.CourierTasks).FirstOrDefaultAsync(item => item.Id == id);
        if (package == null)
        {
            return NotFound("A csomag nem található.");
        }
        if (package.SenderId != userId)
        {
            return Forbid();
        }

        DateTime today = DateRangeHelper.ToLocalDate(DateTime.UtcNow);
        bool validStatus = package.CurrentStatus == PackageStatus.PreBooked || package.CurrentStatus == PackageStatus.AssignedForPickup;
        bool started = package.CourierTasks.Any(task => task.StartedAt != null || task.IsLocked);
        if (package.IsArchived || !validStatus || package.PickupDate.Date <= today || started)
        {
            return Conflict("A csomag csak a felvételt megelőző naptári nap végéig és a futár indulásáig módosítható.");
        }
        if (!BookingRules.IsValidPickupDate(DateOnly.FromDateTime(dto.PickupDate!.Value), DateTime.UtcNow))
        {
            return BadRequest("Az új felvételi nap legkorábban holnap lehet.");
        }

        if (package.CourierId != null)
        {
            var car = await _context.CourierCars.AsNoTracking()
                .FirstOrDefaultAsync(item => item.CourierId == package.CourierId && item.IsActive);
            int? usedSpace = await CourierCapacityHelper.GetUsedSpace(_context, package.CourierId.Value);
            if (car == null || usedSpace == null)
            {
                return Conflict("A futár autója vagy a helyfoglalása nem ellenőrizhető.");
            }
            int availableSpace = car.Capacity - usedSpace.Value + PackageSizeHelper.GetSpace(package.Size);
            if (PackageSizeHelper.GetSpace(dto.Size!) > availableSpace)
            {
                return Conflict("Az új csomagméret már nem fér el a kijelölt futár autójában.");
            }
        }

        var recipient = await _packageService.FindRecipient(dto.RecipientEmail!, dto.RecipientAddress!, package);
        if (recipient.Error != null)
        {
            return BadRequest(recipient.Error);
        }
        if (!package.IsPaid && (package.Size != dto.Size || package.ShippingCost == null))
        {
            var fee = await _context.ShippingFees.SingleOrDefaultAsync(item => item.MaxSize == dto.Size);
            if (fee == null)
            {
                return Conflict("Az új mérethez nincs beállítva szállítási díj.");
            }
            package.ShippingFeeId = fee.Id;
            package.ShippingCost = fee.RegisteredPrice;
        }

        package.SenderName = dto.SenderName!.Trim();
        package.SenderAddress = dto.SenderAddress!.Trim();
        package.SenderPhoneNumber = dto.SenderPhoneNumber!.Trim();
        package.RecipientName = dto.RecipientName!.Trim();
        package.RecipientAddress = dto.RecipientAddress!.Trim();
        package.RecipientEmail = dto.RecipientEmail!.Trim();
        package.RecipientPhoneNumber = dto.RecipientPhoneNumber!.Trim();
        package.RecipientId = recipient.RecipientId;
        package.Size = dto.Size!;
        package.Weight = dto.Weight!.Value;
        package.Value = dto.Value!.Value;
        package.PickupDate = dto.PickupDate.Value.Date;
        package.PickupSlot = dto.PickupSlot;
        _packageService.SetPackageStatus(package, package.CurrentStatus, package.CourierId, DateTime.UtcNow,
            userId, "A feladó módosította az előjegyzést.");
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        return Ok("A csomag adatai módosultak.");
    }

    [Authorize]
    [HttpGet("{id:int}/label")]
    public async Task<IActionResult> DownloadLabel(int id)
    {
        int? userId = await _packageService.GetCurrentUserId(User);
        if (userId == null)
        {
            return Unauthorized("Jelentkezz be újra!");
        }
        var package = await _context.Packages.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id);
        if (package == null)
        {
            return NotFound("A csomag nem található.");
        }
        if (!User.IsInRole("Admin") && package.SenderId != userId && package.RecipientId != userId)
        {
            return Forbid();
        }
        return File(PackageLabelPdf.Create(package), "application/pdf", "csomag-" + package.TrackingNumber + ".pdf");
    }

    private async Task<int?> FindAvailableCourier(string size)
    {
        int requiredSpace = PackageSizeHelper.GetSpace(size);

        var cars = await _context.CourierCars.AsNoTracking()
            .Where(car => car.IsActive && car.Courier != null && car.Courier.IsActive && car.Courier.Role == UserRole.Courier)
            .OrderBy(car => car.CourierId).ToListAsync();

        int? selectedCourierId = null;
        int mostFreeSpace = -1;

        foreach (var car in cars)
        {
            int? usedSpace = await CourierCapacityHelper.GetUsedSpace(_context, car.CourierId!.Value);

            if (usedSpace == null) continue;

            int freeSpace = car.Capacity - usedSpace.Value;

            if (freeSpace >= requiredSpace && freeSpace > mostFreeSpace)
            {
                mostFreeSpace = freeSpace;
                selectedCourierId = car.CourierId;
            }
        }
        return selectedCourierId;
    }

    private Task<List<PackageDTO>> GetMyPackageList(IQueryable<Package> packages, bool history, int userId)
    {
        DateTime today = DateRangeHelper.ToLocalDate(DateTime.UtcNow);
        if (history) packages = packages.Where(package => package.CurrentStatus == PackageStatus.Delivered);
        else packages = packages.Where(package => package.CurrentStatus != PackageStatus.Delivered);

        return packages.OrderByDescending(package => package.CreatedAt).ThenByDescending(package => package.Id)
            .Select(package => new PackageDTO
            {
                Id = package.Id,
                TrackingNumber = package.TrackingNumber,
                SenderId = package.SenderId,
                RecipientId = package.RecipientId,
                SenderName = package.SenderName,
                SenderAddress = package.SenderAddress,
                SenderPhoneNumber = package.SenderPhoneNumber,
                RecipientName = package.RecipientName,
                RecipientAddress = package.RecipientAddress,
                RecipientPhoneNumber = package.RecipientPhoneNumber,
                RecipientEmail = package.RecipientEmail,
                Size = package.Size,
                Weight = package.Weight,
                Value = package.Value,
                IsArchived = package.IsArchived,
                CanEdit = package.SenderId == userId && !package.IsArchived && package.PickupDate > today &&
                    (package.CurrentStatus == PackageStatus.PreBooked || package.CurrentStatus == PackageStatus.AssignedForPickup) &&
                    !package.CourierTasks.Any(task => task.StartedAt != null || task.IsLocked),
                ShippingCost = package.ShippingCost,
                IsPaid = package.IsPaid,
                CurrentStatus = package.CurrentStatus,
                PickupDate = package.PickupDate,
                PickupSlot = package.PickupSlot,
                CreatedAt = DateTime.SpecifyKind(package.CreatedAt, DateTimeKind.Utc)
            }).ToListAsync();
    }

    private bool ValidatePackageCreation(PackageDTO dto)
    {
        if (string.IsNullOrWhiteSpace(dto.SenderName)) ModelState.AddModelError(nameof(dto.SenderName), "Add meg a feladó nevét!");
        if (string.IsNullOrWhiteSpace(dto.SenderAddress)) ModelState.AddModelError(nameof(dto.SenderAddress), "Add meg a feladó címét!");
        if (string.IsNullOrWhiteSpace(dto.SenderPhoneNumber)) ModelState.AddModelError(nameof(dto.SenderPhoneNumber), "Add meg a feladó telefonszámát!");
        if (string.IsNullOrWhiteSpace(dto.RecipientName)) ModelState.AddModelError(nameof(dto.RecipientName), "Add meg a címzett nevét!");
        if (string.IsNullOrWhiteSpace(dto.RecipientAddress)) ModelState.AddModelError(nameof(dto.RecipientAddress), "Add meg a címzett címét!");
        if (string.IsNullOrWhiteSpace(dto.RecipientPhoneNumber)) ModelState.AddModelError(nameof(dto.RecipientPhoneNumber), "Add meg a címzett telefonszámát!");
        if (string.IsNullOrWhiteSpace(dto.RecipientEmail)) ModelState.AddModelError(nameof(dto.RecipientEmail), "Add meg a címzett e-mail-címét!");
        if (dto.Value == null) ModelState.AddModelError(nameof(dto.Value), "Add meg a csomag értékét!");
        if (dto.Weight == null) ModelState.AddModelError(nameof(dto.Weight), "Add meg a csomag tömegét!");
        if (string.IsNullOrWhiteSpace(dto.Size)) ModelState.AddModelError(nameof(dto.Size), "Add meg a csomag méretét!");
        if (dto.PickupDate == null) ModelState.AddModelError(nameof(dto.PickupDate), "Add meg a felvétel napját!");
        if (string.IsNullOrWhiteSpace(dto.PickupSlot)) ModelState.AddModelError(nameof(dto.PickupSlot), "Add meg a felvételi idősávot!");
        return ModelState.IsValid;
    }
}
