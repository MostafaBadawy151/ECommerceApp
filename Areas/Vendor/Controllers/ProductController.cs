using ECommerceApp.Data;
using ECommerceApp.Models;
using ECommerceApp.Services;
using ECommerceApp.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace ECommerceApp.Areas.Vendor.Controllers;

[Area("Vendor")]
[Authorize(Roles = Roles.Vendor)]
public class ProductController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly CloudinaryService _cloudinary;
    private readonly UserManager<ApplicationUser> _userManager;

    public ProductController(ApplicationDbContext db, CloudinaryService cloudinary, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _cloudinary = cloudinary;
        _userManager = userManager;
    }

    private async Task<string?> GetVendorIdAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        return user?.VendorStatus == VendorStatus.Approved ? user.Id : null;
    }

    public async Task<IActionResult> Index()
    {
        var vendorId = await GetVendorIdAsync();
        if (vendorId is null) return RedirectToAction("PendingApproval", "Account", new { area = "" });

        var products = await _db.Products
            .Include(p => p.Category)
            .Include(p => p.Images)
            .Where(p => p.VendorId == vendorId)
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync();

        return View(products);
    }

    public async Task<IActionResult> Create()
    {
        return View("CreateEdit", new ProductViewModel
        {
            IsActive = true,
            Categories = await GetCategoriesSelectList()
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ProductViewModel vm)
    {
        var vendorId = await GetVendorIdAsync();
        if (vendorId is null) return Forbid();

        if (!ModelState.IsValid)
        {
            vm.Categories = await GetCategoriesSelectList();
            return View("CreateEdit", vm);
        }

        var product = new Product
        {
            Name = vm.Name,
            Description = vm.Description,
            Price = vm.Price,
            StockQuantity = vm.StockQuantity,
            CategoryId = vm.CategoryId,
            IsActive = vm.IsActive,
            VendorId = vendorId
        };
        _db.Products.Add(product);
        await _db.SaveChangesAsync();

        await UploadImages(vm.NewImages, product);

        TempData["Success"] = $"Product \"{product.Name}\" created.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var vendorId = await GetVendorIdAsync();
        if (vendorId is null) return Forbid();

        var product = await _db.Products.Include(p => p.Images)
            .FirstOrDefaultAsync(p => p.Id == id && p.VendorId == vendorId);
        if (product is null) return NotFound();

        return View("CreateEdit", new ProductViewModel
        {
            Id = product.Id,
            Name = product.Name,
            Description = product.Description,
            Price = product.Price,
            StockQuantity = product.StockQuantity,
            CategoryId = product.CategoryId,
            IsActive = product.IsActive,
            Categories = await GetCategoriesSelectList(),
            ExistingImages = product.Images.Select(i => new ProductImageViewModel
            {
                Id = i.Id, ImageUrl = i.ImageUrl, PublicId = i.PublicId, IsMain = i.IsMain
            }).ToList()
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(ProductViewModel vm)
    {
        var vendorId = await GetVendorIdAsync();
        if (vendorId is null) return Forbid();

        if (!ModelState.IsValid)
        {
            vm.Categories = await GetCategoriesSelectList();
            vm.ExistingImages = await GetExistingImages(vm.Id);
            return View("CreateEdit", vm);
        }

        var product = await _db.Products.Include(p => p.Images)
            .FirstOrDefaultAsync(p => p.Id == vm.Id && p.VendorId == vendorId);
        if (product is null) return NotFound();

        product.Name = vm.Name;
        product.Description = vm.Description;
        product.Price = vm.Price;
        product.StockQuantity = vm.StockQuantity;
        product.CategoryId = vm.CategoryId;
        product.IsActive = vm.IsActive;
        await _db.SaveChangesAsync();

        await UploadImages(vm.NewImages, product);

        TempData["Success"] = $"Product \"{product.Name}\" updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteImage(int id, int productId)
    {
        var vendorId = await GetVendorIdAsync();
        if (vendorId is null) return Forbid();

        var image = await _db.ProductImages
            .Include(i => i.Product)
            .FirstOrDefaultAsync(i => i.Id == id && i.Product.VendorId == vendorId);

        if (image is not null)
        {
            await _cloudinary.DeleteImageAsync(image.PublicId);
            _db.ProductImages.Remove(image);
            await _db.SaveChangesAsync();
        }
        return RedirectToAction(nameof(Edit), new { id = productId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetMainImage(int id, int productId)
    {
        var vendorId = await GetVendorIdAsync();
        if (vendorId is null) return Forbid();

        var images = await _db.ProductImages
            .Include(i => i.Product)
            .Where(i => i.ProductId == productId && i.Product.VendorId == vendorId)
            .ToListAsync();

        foreach (var img in images) img.IsMain = img.Id == id;
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Edit), new { id = productId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var vendorId = await GetVendorIdAsync();
        if (vendorId is null) return Forbid();

        var product = await _db.Products.Include(p => p.Images)
            .FirstOrDefaultAsync(p => p.Id == id && p.VendorId == vendorId);
        if (product is null) return NotFound();

        foreach (var img in product.Images)
            await _cloudinary.DeleteImageAsync(img.PublicId);

        _db.Products.Remove(product);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Product deleted.";
        return RedirectToAction(nameof(Index));
    }

    private async Task UploadImages(List<IFormFile> files, Product product)
    {
        if (files is null || files.Count == 0) return;
        bool hasMain = await _db.ProductImages.AnyAsync(i => i.ProductId == product.Id && i.IsMain);
        int uploaded = 0;

        foreach (var file in files)
        {
            if (file.Length == 0) continue;
            var (url, publicId) = await _cloudinary.UploadImageAsync(file);
            _db.ProductImages.Add(new ProductImage
            {
                ProductId = product.Id,
                ImageUrl = url,
                PublicId = publicId,
                IsMain = !hasMain && uploaded == 0
            });
            uploaded++;
        }
        if (uploaded > 0) await _db.SaveChangesAsync();
    }

    private async Task<SelectList> GetCategoriesSelectList() =>
        new SelectList(await _db.Categories.OrderBy(c => c.Name).ToListAsync(), "Id", "Name");

    private async Task<List<ProductImageViewModel>> GetExistingImages(int productId) =>
        await _db.ProductImages.Where(i => i.ProductId == productId)
            .Select(i => new ProductImageViewModel { Id = i.Id, ImageUrl = i.ImageUrl, PublicId = i.PublicId, IsMain = i.IsMain })
            .ToListAsync();
}
