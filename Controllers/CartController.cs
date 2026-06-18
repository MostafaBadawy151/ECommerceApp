using ECommerceApp.Data;
using ECommerceApp.Models;
using ECommerceApp.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ECommerceApp.Controllers;

[Authorize(Roles = Roles.Customer)]
public class CartController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public CartController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index()
    {
        var cart = await GetCartWithDetailsAsync();
        if (cart is null) return View(new CartViewModel());

        var vm = BuildViewModel(cart);
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Add(int productId, int quantity = 1)
    {
        var product = await _db.Products.FindAsync(productId);
        if (product is null || !product.IsActive) return NotFound();

        var userId = _userManager.GetUserId(User)!;
        var cart = await _db.Carts.Include(c => c.Items)
            .FirstOrDefaultAsync(c => c.CustomerId == userId);

        if (cart is null)
        {
            cart = new Cart { CustomerId = userId };
            _db.Carts.Add(cart);
            await _db.SaveChangesAsync();
        }

        var existing = cart.Items.FirstOrDefault(i => i.ProductId == productId);
        if (existing is not null)
        {
            existing.Quantity = Math.Min(existing.Quantity + quantity, product.StockQuantity);
        }
        else
        {
            _db.CartItems.Add(new CartItem
            {
                CartId = cart.Id,
                ProductId = productId,
                Quantity = Math.Min(quantity, product.StockQuantity)
            });
        }

        cart.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        TempData["Success"] = $"\"{product.Name}\" added to cart.";

        var referer = Request.Headers["Referer"].ToString();
        return !string.IsNullOrEmpty(referer) ? Redirect(referer) : RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateQuantity(int itemId, int quantity)
    {
        var userId = _userManager.GetUserId(User)!;
        var item = await _db.CartItems
            .Include(ci => ci.Cart)
            .Include(ci => ci.Product)
            .FirstOrDefaultAsync(ci => ci.Id == itemId && ci.Cart.CustomerId == userId);

        if (item is null) return NotFound();

        if (quantity <= 0)
        {
            _db.CartItems.Remove(item);
        }
        else
        {
            item.Quantity = Math.Min(quantity, item.Product.StockQuantity);
            item.Cart.UpdatedAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Remove(int itemId)
    {
        var userId = _userManager.GetUserId(User)!;
        var item = await _db.CartItems
            .Include(ci => ci.Cart)
            .FirstOrDefaultAsync(ci => ci.Id == itemId && ci.Cart.CustomerId == userId);

        if (item is not null)
        {
            _db.CartItems.Remove(item);
            item.Cart.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Clear()
    {
        var userId = _userManager.GetUserId(User)!;
        var cart = await _db.Carts.Include(c => c.Items)
            .FirstOrDefaultAsync(c => c.CustomerId == userId);

        if (cart is not null)
        {
            _db.CartItems.RemoveRange(cart.Items);
            cart.AppliedPromotionId = null;
            cart.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
        }

        TempData["Success"] = "Cart cleared.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ApplyPromotion(string code)
    {
        var userId = _userManager.GetUserId(User)!;
        var cart = await GetCartWithDetailsAsync();

        if (cart is null || !cart.Items.Any())
        {
            TempData["Error"] = "Your cart is empty.";
            return RedirectToAction(nameof(Index));
        }

        var now = DateTime.UtcNow;
        var promo = await _db.Promotions
            .Include(p => p.Category)
            .FirstOrDefaultAsync(p => p.Code.ToUpper() == code.ToUpper().Trim()
                                   && p.IsActive
                                   && p.StartDate <= now
                                   && p.EndDate >= now);

        if (promo is null)
        {
            TempData["Error"] = "Invalid or expired promo code.";
            return RedirectToAction(nameof(Index));
        }

        if (promo.UsageLimit.HasValue && promo.UsageCount >= promo.UsageLimit)
        {
            TempData["Error"] = "This promo code has reached its usage limit.";
            return RedirectToAction(nameof(Index));
        }

        // For category-specific promotions, check cart has at least one matching item
        if (promo.CategoryId.HasValue)
        {
            var hasMatchingItem = cart.Items.Any(i => i.Product.CategoryId == promo.CategoryId);
            if (!hasMatchingItem)
            {
                TempData["Error"] = $"This promo only applies to {promo.Category?.Name} products.";
                return RedirectToAction(nameof(Index));
            }
        }

        cart.AppliedPromotionId = promo.Id;
        cart.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        TempData["Success"] = $"Promo \"{promo.Name}\" applied — {promo.DiscountPercentage}% off!";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RemovePromotion()
    {
        var userId = _userManager.GetUserId(User)!;
        var cart = await _db.Carts.FirstOrDefaultAsync(c => c.CustomerId == userId);
        if (cart is not null)
        {
            cart.AppliedPromotionId = null;
            await _db.SaveChangesAsync();
        }
        return RedirectToAction(nameof(Index));
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private async Task<Cart?> GetCartWithDetailsAsync()
    {
        var userId = _userManager.GetUserId(User)!;
        return await _db.Carts
            .Include(c => c.Items)
                .ThenInclude(i => i.Product)
                    .ThenInclude(p => p.Category)
            .Include(c => c.Items)
                .ThenInclude(i => i.Product)
                    .ThenInclude(p => p.Images)
            .Include(c => c.AppliedPromotion)
                .ThenInclude(p => p!.Category)
            .FirstOrDefaultAsync(c => c.CustomerId == userId);
    }

    private static CartViewModel BuildViewModel(Cart cart) => new()
    {
        AppliedPromotion = cart.AppliedPromotion,
        Items = cart.Items.Select(i =>
        {
            var mainImg = i.Product.Images.FirstOrDefault(img => img.IsMain)
                       ?? i.Product.Images.FirstOrDefault();
            return new CartItemViewModel
            {
                Id = i.Id,
                ProductId = i.ProductId,
                ProductName = i.Product.Name,
                ImageUrl = mainImg?.ImageUrl,
                CategoryName = i.Product.Category.Name,
                CategoryId = i.Product.CategoryId,
                UnitPrice = i.Product.Price,
                Quantity = i.Quantity,
                MaxQuantity = i.Product.StockQuantity
            };
        }).ToList()
    };
}
