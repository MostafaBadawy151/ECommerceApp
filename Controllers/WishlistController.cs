using ECommerceApp.Data;
using ECommerceApp.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ECommerceApp.Controllers;

[Authorize(Roles = Roles.Customer)]
public class WishlistController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public WishlistController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index()
    {
        var userId = _userManager.GetUserId(User)!;

        var items = await _db.WishlistItems
            .Include(w => w.Product).ThenInclude(p => p.Category)
            .Include(w => w.Product).ThenInclude(p => p.Images)
            .Include(w => w.Product).ThenInclude(p => p.Reviews)
            .Where(w => w.CustomerId == userId)
            .OrderByDescending(w => w.AddedAt)
            .ToListAsync();

        return View(items);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Toggle(int productId)
    {
        var userId = _userManager.GetUserId(User)!;

        var existing = await _db.WishlistItems
            .FirstOrDefaultAsync(w => w.CustomerId == userId && w.ProductId == productId);

        if (existing is not null)
        {
            _db.WishlistItems.Remove(existing);
            await _db.SaveChangesAsync();
            TempData["Success"] = "Removed from wishlist.";
        }
        else
        {
            var productExists = await _db.Products.AnyAsync(p => p.Id == productId && p.IsActive);
            if (!productExists) return NotFound();

            _db.WishlistItems.Add(new WishlistItem
            {
                CustomerId = userId,
                ProductId = productId
            });
            await _db.SaveChangesAsync();
            TempData["Success"] = "Added to wishlist!";
        }

        var referer = Request.Headers["Referer"].ToString();
        return !string.IsNullOrEmpty(referer) ? Redirect(referer) : RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Remove(int id)
    {
        var userId = _userManager.GetUserId(User)!;

        var item = await _db.WishlistItems
            .FirstOrDefaultAsync(w => w.Id == id && w.CustomerId == userId);

        if (item is not null)
        {
            _db.WishlistItems.Remove(item);
            await _db.SaveChangesAsync();
            TempData["Success"] = "Item removed from wishlist.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MoveToCart(int id)
    {
        var userId = _userManager.GetUserId(User)!;

        var wishItem = await _db.WishlistItems
            .Include(w => w.Product)
            .FirstOrDefaultAsync(w => w.Id == id && w.CustomerId == userId);

        if (wishItem is null) return NotFound();

        if (wishItem.Product.StockQuantity == 0)
        {
            TempData["Error"] = $"\"{wishItem.Product.Name}\" is out of stock.";
            return RedirectToAction(nameof(Index));
        }

        // Get or create cart
        var cart = await _db.Carts.Include(c => c.Items)
            .FirstOrDefaultAsync(c => c.CustomerId == userId);

        if (cart is null)
        {
            cart = new Cart { CustomerId = userId };
            _db.Carts.Add(cart);
            await _db.SaveChangesAsync();
        }

        var cartItem = cart.Items.FirstOrDefault(ci => ci.ProductId == wishItem.ProductId);
        if (cartItem is not null)
        {
            cartItem.Quantity++;
        }
        else
        {
            _db.CartItems.Add(new CartItem
            {
                CartId = cart.Id,
                ProductId = wishItem.ProductId,
                Quantity = 1
            });
        }

        _db.WishlistItems.Remove(wishItem);
        cart.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        TempData["Success"] = $"\"{wishItem.Product.Name}\" moved to cart.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Clear()
    {
        var userId = _userManager.GetUserId(User)!;

        var items = await _db.WishlistItems
            .Where(w => w.CustomerId == userId)
            .ToListAsync();

        _db.WishlistItems.RemoveRange(items);
        await _db.SaveChangesAsync();

        TempData["Success"] = "Wishlist cleared.";
        return RedirectToAction(nameof(Index));
    }
}
