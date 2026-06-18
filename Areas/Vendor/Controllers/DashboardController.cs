using ECommerceApp.Data;
using ECommerceApp.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ECommerceApp.Areas.Vendor.Controllers;

[Area("Vendor")]
[Authorize(Roles = Roles.Vendor)]
public class DashboardController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public DashboardController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user?.VendorStatus != VendorStatus.Approved)
            return RedirectToAction("PendingApproval", "Account", new { area = "" });

        var vendorId = user.Id;

        ViewBag.TotalProducts = await _db.Products.CountAsync(p => p.VendorId == vendorId);
        ViewBag.TotalOrders = await _db.OrderItems
            .Where(oi => oi.VendorId == vendorId)
            .Select(oi => oi.OrderId)
            .Distinct()
            .CountAsync();
        ViewBag.TotalRevenue = await _db.OrderItems
            .Where(oi => oi.VendorId == vendorId && oi.Order.Status != OrderStatus.Cancelled)
            .SumAsync(oi => (decimal?)(oi.UnitPrice * oi.Quantity)) ?? 0;
        ViewBag.LowStock = await _db.Products
            .CountAsync(p => p.VendorId == vendorId && p.StockQuantity < 5);

        return View();
    }
}
