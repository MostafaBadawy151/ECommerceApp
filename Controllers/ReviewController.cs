using ECommerceApp.Data;
using ECommerceApp.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace ECommerceApp.Controllers;

[Authorize(Roles = Roles.Customer)]
public class ReviewController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public ReviewController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(int productId, int rating, string? comment)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Forbid();

        bool alreadyReviewed = _db.Reviews.Any(r => r.ProductId == productId && r.CustomerId == user.Id);
        if (alreadyReviewed)
        {
            TempData["Error"] = "You have already reviewed this product.";
            return RedirectToAction("Details", "Shop", new { id = productId });
        }

        if (rating < 1 || rating > 5)
        {
            TempData["Error"] = "Please select a rating between 1 and 5.";
            return RedirectToAction("Details", "Shop", new { id = productId });
        }

        _db.Reviews.Add(new Review
        {
            ProductId = productId,
            CustomerId = user.Id,
            Rating = rating,
            Comment = comment?.Trim()
        });
        await _db.SaveChangesAsync();

        TempData["Success"] = "Your review has been submitted.";
        return RedirectToAction("Details", "Shop", new { id = productId, fragment = "reviews" });
    }
}
