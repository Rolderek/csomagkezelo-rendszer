using Csomagkuldo.Data;
using Csomagkuldo.Enums;
using Csomagkuldo.Models;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace Csomagkuldo.Services;

public class PackageService
{
    private readonly AppDbContext _context;

    public PackageService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<(Package? Package, User? Courier, string? Error)>
        GetPackageAndCourier(int packageId, int courierId)
    {
        var package = await _context.Packages.FindAsync(packageId);
        if (package == null)
            return (null, null, "Csomag nem található");

        var courier = await _context.Users.FindAsync(courierId);
        if (courier == null)
            return (package, null, "Futár nem található");

        return (package, courier, null);
    }

    public async Task<(int? RecipientId, string? Error)> FindRecipient(
        string email, string address, Package? currentPackage = null)
    {
        string normalizedEmail = email.Trim().ToUpperInvariant();
        string normalizedAddress = address.Trim().ToUpperInvariant();
        if (currentPackage?.RecipientId != null &&
            currentPackage.RecipientEmail?.Trim().ToUpperInvariant() == normalizedEmail &&
            currentPackage.RecipientAddress.Trim().ToUpperInvariant() == normalizedAddress)
        {
            return (currentPackage.RecipientId, null);
        }

        var recipientIds = await _context.Users
            .Where(user => user.IsActive && user.Email != null &&
                user.Email.Trim().ToUpper() == normalizedEmail &&
                user.Address.Trim().ToUpper() == normalizedAddress)
            .Select(user => user.Id).Take(2).ToListAsync();
        if (recipientIds.Count > 1)
        {
            return (null, "A címzett e-mail-címével és címével több felhasználó található. Ellenőrizd az adatokat!");
        }
        return (recipientIds.Count == 1 ? recipientIds[0] : null, null);
    }

    public async Task<int?> GetCurrentUserId(ClaimsPrincipal user)
    {
        if (!int.TryParse(user.FindFirst("id")?.Value, out int userId) || userId <= 0)
        {
            return null;
        }

        bool userExists = await _context.Users.AnyAsync(item => item.Id == userId && item.IsActive);
        if (!userExists)
        {
            return null;
        }

        return userId;
    }

    public void AssignPackage(Package package, int courierId, CourierTaskType taskType, DateTime assignedAt,
        int? changedByUserId)
    {
        package.CourierId = courierId;
        _context.CourierTasks.Add(new CourierTask
        {
            Package = package,
            CourierId = courierId,
            TaskType = taskType,
            Status = CourierTaskStatus.Assigned,
            AssignmentTime = assignedAt
        });
        PackageStatus status = taskType == CourierTaskType.Pickup
            ? PackageStatus.AssignedForPickup
            : PackageStatus.AssignedForDelivery;
        SetPackageStatus(package, status, courierId, assignedAt, changedByUserId);
    }

    public void SetPackageStatus(Package package, PackageStatus status, int? courierId, DateTime changedAt,
        int? changedByUserId, string? description = null)
    {
        package.CurrentStatus = status;
        _context.PackageStatuses.Add(new PackageStatusHistory
        {
            Package = package,
            CourierId = courierId,
            ChangedByUserId = changedByUserId,
            Status = status,
            Description = description,
            ChangedAt = changedAt
        });
    }
}
