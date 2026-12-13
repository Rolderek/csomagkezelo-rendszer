using Csomagkuldo.Data;
using Csomagkuldo.DTOs;
using Csomagkuldo.Enums;
using Csomagkuldo.Helpers;
using Csomagkuldo.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Csomagkuldo.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Admin")]
public class StatisticsController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly int _warehouseCapacity;

    public StatisticsController(AppDbContext context, IConfiguration configuration)
    {
        _context = context;
        _warehouseCapacity = configuration.GetValue<int>("Warehouse:Capacity");
    }

    [HttpGet("warehouse")]
    public async Task<IActionResult> GetWarehouse(DateTime? from, DateTime? to)
    {
        if (!TryGetDateRange(from, to, out DateTime? start, out DateTime? end))
        {
            return ValidationProblem(ModelState);
        }
        if (_warehouseCapacity <= 0)
        {
            return Conflict("A raktár kapacitása nincs megfelelően beállítva.");
        }

        var sizes = await _context.Packages.AsNoTracking()
            .Where(package => !package.IsArchived &&
                (package.CurrentStatus == PackageStatus.AtWarehouse ||
                    package.CurrentStatus == PackageStatus.AssignedForDelivery))
            .Select(package => package.Size).ToListAsync();
        int? usedCapacity = PackageSizeHelper.GetTotalSpace(sizes);
        if (usedCapacity == null)
        {
            return Conflict("Ismeretlen csomagméret miatt a raktár telítettsége nem számítható ki.");
        }

        var query = _context.WarehouseLogs.AsNoTracking();
        if (start != null)
        {
            query = query.Where(log => log.Date >= start.Value);
        }
        if (end != null)
        {
            query = query.Where(log => log.Date < end.Value);
        }
        var logs = await query.OrderBy(log => log.Date).ThenBy(log => log.Id).ToListAsync();
        var history = logs.Select(log => new WarehouseLogDTO
        {
            Id = log.Id,
            Date = DateTime.SpecifyKind(log.Date, DateTimeKind.Utc),
            PackageCount = log.PackageCount,
            Capacity = log.Capacity,
            UsedCapacity = log.UsedCapacity,
            UtilizationPercent = log.Capacity > 0 && log.UsedCapacity != null
                ? Math.Round(100.0 * log.UsedCapacity.Value / log.Capacity.Value, 2) : null
        }).ToList();

        return Ok(new
        {
            Capacity = _warehouseCapacity,
            UsedCapacity = usedCapacity.Value,
            PackageCount = sizes.Count,
            UtilizationPercent = Math.Round(100.0 * usedCapacity.Value / _warehouseCapacity, 2),
            History = history
        });
    }

    [HttpGet("couriers")]
    public async Task<IActionResult> GetCouriers(DateTime? from, DateTime? to)
    {
        if (!TryGetDateRange(from, to, out DateTime? start, out DateTime? end))
        {
            return ValidationProblem(ModelState);
        }

        var query = _context.Packages.AsNoTracking()
            .Where(package => package.StatusHistory.Any(history => history.Status == PackageStatus.Delivered));
        if (start != null)
        {
            query = query.Where(package => package.StatusHistory.Any(history =>
                history.Status == PackageStatus.Delivered && history.ChangedAt >= start.Value));
        }
        if (end != null)
        {
            query = query.Where(package => package.StatusHistory.Any(history =>
                history.Status == PackageStatus.Delivered && history.ChangedAt < end.Value));
        }
        var packages = await query.Include(package => package.StatusHistory).ToListAsync();
        var deliveries = new List<(int CourierId, DateTime Date, double? Hours)>();

        foreach (var package in packages)
        {
            PackageStatus? previousStatus = null;
            DateTime? pickedUpAt = null;
            PackageStatusHistory? delivered = null;
            foreach (var history in package.StatusHistory.OrderBy(history => history.ChangedAt).ThenBy(history => history.Id))
            {
                if (pickedUpAt == null && previousStatus == PackageStatus.AssignedForPickup &&
                    history.Status == PackageStatus.InTransitToWarehouse)
                {
                    pickedUpAt = history.ChangedAt;
                }
                if (history.Status == PackageStatus.Delivered && previousStatus != PackageStatus.Delivered)
                {
                    delivered = history;
                }
                previousStatus = history.Status;
            }

            if (delivered == null || (start != null && delivered.ChangedAt < start.Value) ||
                (end != null && delivered.ChangedAt >= end.Value))
            {
                continue;
            }
            int? courierId = delivered.CourierId ?? package.CourierId;
            if (courierId == null)
            {
                continue;
            }
            double? hours = pickedUpAt != null && pickedUpAt.Value <= delivered.ChangedAt
                ? (delivered.ChangedAt - pickedUpAt.Value).TotalHours : null;
            deliveries.Add((courierId.Value, DateRangeHelper.ToLocalDate(delivered.ChangedAt), hours));
        }

        var courierIds = deliveries.Select(delivery => delivery.CourierId).Distinct().ToList();
        var names = await _context.Users.AsNoTracking().Where(user => courierIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => (user.LastName + " " + user.FirstName).Trim());
        var result = deliveries.GroupBy(delivery => new { delivery.CourierId, delivery.Date })
            .OrderBy(group => group.Key.Date).ThenBy(group => group.Key.CourierId)
            .Select(group => new
            {
                group.Key.CourierId,
                CourierName = names.GetValueOrDefault(group.Key.CourierId),
                group.Key.Date,
                DeliveredCount = group.Count(),
                AverageDeliveryHours = group.Any(delivery => delivery.Hours == null)
                    ? (double?)null : Math.Round(group.Average(delivery => delivery.Hours!.Value), 2)
            }).ToList();
        return Ok(result);
    }

    private bool TryGetDateRange(DateTime? from, DateTime? to, out DateTime? start, out DateTime? end)
    {
        start = null;
        end = null;
        if (from != null && to != null && from.Value.Date > to.Value.Date)
        {
            ModelState.AddModelError(nameof(to), "A zárónap nem lehet korábbi a kezdőnapnál.");
            return false;
        }
        try
        {
            start = from == null ? null : DateRangeHelper.GetUtcRange("day", from.Value).Start;
            end = to == null ? null : DateRangeHelper.GetUtcRange("day", to.Value).End;
        }
        catch (ArgumentException)
        {
            ModelState.AddModelError(nameof(from), "Adj meg érvényes dátumtartományt!");
        }
        return ModelState.IsValid;
    }
}
