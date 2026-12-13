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
[Route("api/Package")]
[Authorize(Roles = "Courier,Admin")]
public class CourierHistoryController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly PackageService _packageService;

    public CourierHistoryController(AppDbContext context, PackageService packageService)
    {
        _context = context;
        _packageService = packageService;
    }

    [HttpGet("{courierid}/history")]
    [ProducesResponseType(typeof(List<CourierTaskDTO>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetHistory(int courierId, [FromQuery] string period = "day",
        [FromQuery] DateTime? date = null)
    {
        int? userId = await _packageService.GetCurrentUserId(User);
        if (userId == null)
        {
            return Unauthorized("A bejelentkezés érvénytelen. Jelentkezz be újra!");
        }
        if (courierId <= 0)
        {
            return BadRequest("Adj meg egy érvényes futárazonosítót!");
        }
        if (!User.IsInRole("Admin") && userId != courierId)
        {
            return Forbid();
        }
        if (!await _context.Users.AnyAsync(user => user.Id == courierId))
        {
            return NotFound("A futár nem található.");
        }

        (DateTime Start, DateTime End) range;
        try
        {
            DateTime selectedDate = date ?? DateRangeHelper.ToLocalDate(DateTime.UtcNow);
            range = DateRangeHelper.GetUtcRange(period, selectedDate);
        }
        catch (ArgumentException)
        {
            return BadRequest("Adj meg érvényes dátumot és day, week vagy month időszakot!");
        }

        var tasks = await _context.CourierTasks.AsNoTracking().AsSplitQuery()
            .Where(task => task.CourierId == courierId && task.Status == CourierTaskStatus.Completed &&
                (task.CompletedAt == null || (task.CompletedAt >= range.Start && task.CompletedAt < range.End)))
            .Include(task => task.Package).ThenInclude(package => package.StatusHistory)
            .ToListAsync();
        if (tasks.Count == 0)
        {
            return Ok(new List<CourierTaskDTO>());
        }

        var packageIds = tasks.Select(task => task.PackageId).Distinct().ToList();
        var assignments = await _context.CourierTasks.AsNoTracking()
            .Where(task => packageIds.Contains(task.PackageId)).ToListAsync();

        var result = new List<CourierTaskDTO>();
        foreach (var task in tasks)
        {
            DateTime? completedAt = task.CompletedAt;
            CourierTaskResult? taskResult = task.Result;
            if (completedAt == null && taskResult == null)
            {
                completedAt = FindLegacyCompletion(task, assignments);
                if (completedAt != null)
                {
                    taskResult = CourierTaskResult.Succeeded;
                }
            }
            if (completedAt.HasValue && (completedAt.Value < range.Start || completedAt.Value >= range.End))
            {
                continue;
            }

            result.Add(new CourierTaskDTO
            {
                Id = task.Id, CourierId = task.CourierId, PackageId = task.PackageId,
                TaskType = task.TaskType, Status = task.Status, IsLocked = task.IsLocked,
                AssignmentTime = DateTime.SpecifyKind(task.AssignmentTime, DateTimeKind.Utc),
                StartedAt = AsUtc(task.StartedAt), CompletedAt = AsUtc(completedAt),
                Result = taskResult, FailureReason = task.FailureReason,
                Package = new PackageDTO
                {
                    Id = task.PackageId, TrackingNumber = task.Package.TrackingNumber,
                    SenderName = task.Package.SenderName, SenderAddress = task.Package.SenderAddress,
                    SenderPhoneNumber = task.Package.SenderPhoneNumber,
                    RecipientName = task.Package.RecipientName, RecipientAddress = task.Package.RecipientAddress,
                    RecipientPhoneNumber = task.Package.RecipientPhoneNumber,
                    Size = task.Package.Size, Weight = task.Package.Weight,
                    CurrentStatus = task.Package.CurrentStatus, PickupDate = task.Package.PickupDate,
                    PickupSlot = task.Package.PickupSlot, ShippingCost = task.Package.ShippingCost,
                    IsPaid = task.Package.IsPaid, IsArchived = task.Package.IsArchived
                }
            });
        }
        return Ok(result.OrderByDescending(task => task.CompletedAt.HasValue)
            .ThenByDescending(task => task.CompletedAt).ThenByDescending(task => task.Id).ToList());
    }

    private static DateTime? FindLegacyCompletion(CourierTask task, List<CourierTask> assignments)
    {
        DateTime? nextAssignment = assignments.Where(other =>
                other.PackageId == task.PackageId && other.Id != task.Id && other.AssignmentTime >= task.AssignmentTime)
            .OrderBy(other => other.AssignmentTime).ThenBy(other => other.Id)
            .Select(other => (DateTime?)other.AssignmentTime).FirstOrDefault();

        DateTime startedAt = task.StartedAt ?? task.AssignmentTime;
        PackageStatus completedStatus = task.TaskType == CourierTaskType.Pickup
            ? PackageStatus.AtWarehouse : PackageStatus.Delivered;
        var events = task.Package.StatusHistory.Where(history =>
            history.CourierId == task.CourierId && history.Status == completedStatus &&
            history.ChangedAt >= task.AssignmentTime && history.ChangedAt >= startedAt &&
            (nextAssignment == null || history.ChangedAt < nextAssignment.Value)).ToList();

        return events.Count == 1 ? events[0].ChangedAt : null;
    }

    private static DateTime? AsUtc(DateTime? time)
    {
        return time == null ? null : DateTime.SpecifyKind(time.Value, DateTimeKind.Utc);
    }
}
