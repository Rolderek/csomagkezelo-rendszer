using System.ComponentModel.DataAnnotations;
using System.Data;
using Csomagkuldo.Data;
using Csomagkuldo.DTOs;
using Csomagkuldo.Enums;
using Csomagkuldo.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Csomagkuldo.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public class UserController : ControllerBase
{
    private readonly AppDbContext _context;

    public UserController(AppDbContext context)
    {
        _context = context;
    }

    [Authorize(Roles = "Admin")]
    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var users = await _context.Users.AsNoTracking()
            .OrderBy(user => user.LastName).ThenBy(user => user.FirstName).ThenBy(user => user.Id)
            .ToListAsync();
        return Ok(users.Select(ToDto));
    }

    [Authorize(Roles = "WarehouseOperator,Admin")]
    [HttpGet("couriers")]
    public async Task<IActionResult> GetCouriers()
    {
        var couriers = await _context.Users.AsNoTracking()
            .Where(user => user.Role == UserRole.Courier && user.IsActive)
            .OrderBy(user => user.LastName).ThenBy(user => user.FirstName).ThenBy(user => user.Id)
            .Select(user => new UserDTO
            {
                Id = user.Id,
                FirstName = user.FirstName,
                LastName = user.LastName
            }).ToListAsync();
        return Ok(couriers);
    }

    [Authorize(Roles = "WarehouseOperator,Admin")]
    [HttpGet("customers")]
    public async Task<IActionResult> GetCustomers(string? search)
    {
        var query = _context.Users.AsNoTracking().Where(user => user.IsActive);
        if (!string.IsNullOrWhiteSpace(search))
        {
            string text = search.Trim();
            query = query.Where(user => user.FirstName.Contains(text) || user.LastName.Contains(text) ||
                user.UserName!.Contains(text) || user.Email!.Contains(text));
        }

        var users = await query.OrderBy(user => user.LastName).ThenBy(user => user.FirstName)
            .Take(50).ToListAsync();
        return Ok(users.Select(user => new UserDTO
        {
            Id = user.Id,
            UserName = user.UserName,
            FirstName = user.FirstName,
            LastName = user.LastName,
            Email = user.Email,
            PhoneNumber = user.PhoneNumber,
            Address = user.Address
        }));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        if (!User.IsInRole("Admin") && User.FindFirst("id")?.Value != id.ToString())
        {
            return Forbid();
        }

        var user = await _context.Users.AsNoTracking().FirstOrDefaultAsync(user => user.Id == id);
        if (user == null)
        {
            return NotFound("A felhasználó nem található.");
        }
        return Ok(ToDto(user));
    }

    [HttpPut("update/{id:int}")]
    public async Task<IActionResult> Update(int id, UserDTO dto)
    {
        bool isAdmin = User.IsInRole("Admin");
        if (!isAdmin && User.FindFirst("id")?.Value != id.ToString())
        {
            return Forbid();
        }
        if (!ValidateUserData(dto))
        {
            return ValidationProblem(ModelState);
        }

        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var user = await _context.Users.FindAsync(id);
        if (user == null)
        {
            return NotFound("A felhasználó nem található.");
        }

        UserRole newRole = dto.Role ?? user.Role;
        bool newActive = dto.IsActive ?? user.IsActive;
        if (!isAdmin && (newRole != user.Role || newActive != user.IsActive))
        {
            return Forbid();
        }
        if (!Enum.IsDefined(newRole))
        {
            return BadRequest("Ismeretlen szerepkör.");
        }
        if ((!newActive || newRole != UserRole.Courier) && await HasActiveTasks(id))
        {
            return Conflict("A futár aktív feladatait előbb másik futárnak kell átadni.");
        }
        if (user.IsActive && user.Role == UserRole.Admin && (!newActive || newRole != UserRole.Admin) &&
            !await HasAnotherActiveAdmin(id))
        {
            return Conflict("Az utolsó aktív adminisztrátor nem archiválható és nem veszítheti el a szerepkörét.");
        }

        string userName = dto.UserName!.Trim();
        string email = dto.Email!.Trim();
        string normalizedName = userName.ToUpperInvariant();
        string normalizedEmail = email.ToUpperInvariant();
        if (await _context.Users.AnyAsync(other => other.Id != id &&
            other.UserName != null && other.UserName.Trim().ToUpper() == normalizedName))
        {
            return Conflict("Ez a felhasználónév már foglalt.");
        }
        if (await _context.Users.AnyAsync(other => other.Id != id &&
            other.Email != null && other.Email.Trim().ToUpper() == normalizedEmail))
        {
            return Conflict("Ez az e-mail-cím már foglalt.");
        }

        user.UserName = userName;
        user.NormalizedUserName = normalizedName;
        user.FirstName = dto.FirstName!.Trim();
        user.LastName = dto.LastName!.Trim();
        user.Email = email;
        user.NormalizedEmail = normalizedEmail;
        user.PhoneNumber = dto.PhoneNumber?.Trim();
        user.Address = dto.Address!.Trim();
        if (user.Role != newRole || user.IsActive != newActive)
        {
            user.SecurityStamp = Guid.NewGuid().ToString();
        }
        user.Role = newRole;
        user.IsActive = newActive;
        if (!newActive || newRole != UserRole.Courier)
        {
            await ReleaseCar(id);
        }

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        return Ok(ToDto(user));
    }

    [HttpDelete("me")]
    public async Task<IActionResult> DeleteOwnAccount()
    {
        if (!int.TryParse(User.FindFirst("id")?.Value, out int userId))
        {
            return Unauthorized();
        }
        return await ArchiveUser(userId);
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("{id:int}")]
    public Task<IActionResult> Delete(int id)
    {
        return ArchiveUser(id);
    }

    private async Task<IActionResult> ArchiveUser(int id)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var user = await _context.Users.FindAsync(id);
        if (user == null)
        {
            return NotFound("A felhasználó nem található.");
        }
        if (!user.IsActive)
        {
            return NoContent();
        }
        if (await HasActiveTasks(id))
        {
            return Conflict("A futár aktív feladatait előbb másik futárnak kell átadni.");
        }
        if (user.Role == UserRole.Admin && !await HasAnotherActiveAdmin(id))
        {
            return Conflict("Az utolsó aktív adminisztrátor nem archiválható.");
        }

        user.IsActive = false;
        user.SecurityStamp = Guid.NewGuid().ToString();
        await ReleaseCar(id);
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        return NoContent();
    }

    private Task<bool> HasActiveTasks(int userId)
    {
        return _context.CourierTasks.AnyAsync(task =>
            task.CourierId == userId && task.Status != CourierTaskStatus.Completed);
    }

    private Task<bool> HasAnotherActiveAdmin(int userId)
    {
        return _context.Users.AnyAsync(user => user.Id != userId && user.IsActive && user.Role == UserRole.Admin);
    }

    private async Task ReleaseCar(int userId)
    {
        var car = await _context.CourierCars.FirstOrDefaultAsync(car => car.CourierId == userId);
        if (car != null)
        {
            car.CourierId = null;
        }
    }

    private bool ValidateUserData(UserDTO dto)
    {
        if (string.IsNullOrWhiteSpace(dto.UserName) || dto.UserName.Length > 100)
        {
            ModelState.AddModelError(nameof(dto.UserName), "Adj meg legfeljebb 100 karakteres felhasználónevet!");
        }
        if (string.IsNullOrWhiteSpace(dto.FirstName) || dto.FirstName.Length > 150)
        {
            ModelState.AddModelError(nameof(dto.FirstName), "Add meg a keresztnevet, legfeljebb 150 karakterrel!");
        }
        if (string.IsNullOrWhiteSpace(dto.LastName) || dto.LastName.Length > 150)
        {
            ModelState.AddModelError(nameof(dto.LastName), "Add meg a vezetéknevet, legfeljebb 150 karakterrel!");
        }
        if (string.IsNullOrWhiteSpace(dto.Email) || dto.Email.Length > 254 || !new EmailAddressAttribute().IsValid(dto.Email.Trim()))
        {
            ModelState.AddModelError(nameof(dto.Email), "Adj meg érvényes e-mail-címet!");
        }
        if (string.IsNullOrWhiteSpace(dto.Address) || dto.Address.Length > 300)
        {
            ModelState.AddModelError(nameof(dto.Address), "Add meg a címet, legfeljebb 300 karakterrel!");
        }
        if (dto.PhoneNumber?.Length > 30 ||
            (!string.IsNullOrWhiteSpace(dto.PhoneNumber) && !new PhoneAttribute().IsValid(dto.PhoneNumber)))
        {
            ModelState.AddModelError(nameof(dto.PhoneNumber), "Adj meg érvényes telefonszámot!");
        }
        return ModelState.IsValid;
    }

    private static UserDTO ToDto(User user)
    {
        return new UserDTO
        {
            Id = user.Id,
            UserName = user.UserName,
            FirstName = user.FirstName,
            LastName = user.LastName,
            Email = user.Email,
            Address = user.Address,
            PhoneNumber = user.PhoneNumber,
            Role = user.Role,
            IsActive = user.IsActive
        };
    }
}
