using ECommerceApp.Data;
using ECommerceApp.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ECommerceApp.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = Roles.Admin)]
public class DashboardController : Controller
{
    private readonly ApplicationDbContext _db;

    public DashboardController(ApplicationDbContext db) => _db = db;

    public async Task<IActionResult> Index()
    {
        ViewBag.TotalProducts = await _db.Products.CountAsync();
        ViewBag.TotalOrders = await _db.Orders.CountAsync();
        ViewBag.TotalCustomers = await _db.Users
            .Where(u => u.VendorStatus == VendorStatus.NotApplicable)
            .CountAsync();
        ViewBag.PendingVendors = await _db.Users
            .Where(u => u.VendorStatus == VendorStatus.Pending)
            .CountAsync();
        ViewBag.TotalRevenue = await _db.Orders
            .Where(o => o.Status != OrderStatus.Cancelled)
            .SumAsync(o => (decimal?)o.Total) ?? 0;

        return View();
    }
}
