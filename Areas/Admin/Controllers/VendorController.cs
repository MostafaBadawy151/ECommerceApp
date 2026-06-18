using ECommerceApp.Data;
using ECommerceApp.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ECommerceApp.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = Roles.Admin)]
public class VendorController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public VendorController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index()
    {
        var vendors = await _db.Users
            .Where(u => u.VendorStatus != VendorStatus.NotApplicable)
            .OrderBy(u => u.VendorStatus)
            .ThenBy(u => u.CreatedAt)
            .ToListAsync();
        return View(vendors);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null) return NotFound();

        user.VendorStatus = VendorStatus.Approved;
        await _userManager.UpdateAsync(user);
        TempData["Success"] = $"{user.FirstName} {user.LastName} approved as vendor.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null) return NotFound();

        user.VendorStatus = VendorStatus.Rejected;
        await _userManager.UpdateAsync(user);
        TempData["Success"] = $"{user.FirstName} {user.LastName}'s vendor application rejected.";
        return RedirectToAction(nameof(Index));
    }
}
