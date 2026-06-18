using ECommerceApp.Data;
using ECommerceApp.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ECommerceApp.Areas.Vendor.Controllers;

[Area("Vendor")]
[Authorize(Roles = Roles.Vendor)]
public class OrderController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public OrderController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index()
    {
        var vendorId = _userManager.GetUserId(User)!;

        var orderIds = await _db.OrderItems
            .Where(oi => oi.VendorId == vendorId)
            .Select(oi => oi.OrderId)
            .Distinct()
            .ToListAsync();

        var orders = await _db.Orders
            .Include(o => o.Customer)
            .Include(o => o.OrderItems.Where(oi => oi.VendorId == vendorId))
                .ThenInclude(oi => oi.Product)
            .Where(o => orderIds.Contains(o.Id))
            .OrderByDescending(o => o.CreatedAt)
            .ToListAsync();

        return View(orders);
    }

    public async Task<IActionResult> Details(int id)
    {
        var vendorId = _userManager.GetUserId(User)!;

        var order = await _db.Orders
            .Include(o => o.Customer)
            .Include(o => o.OrderItems.Where(oi => oi.VendorId == vendorId))
                .ThenInclude(oi => oi.Product).ThenInclude(p => p.Images)
            .FirstOrDefaultAsync(o => o.Id == id &&
                o.OrderItems.Any(oi => oi.VendorId == vendorId));

        if (order is null) return NotFound();
        return View(order);
    }
}
