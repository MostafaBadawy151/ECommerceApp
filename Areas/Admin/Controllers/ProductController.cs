using ECommerceApp.Data;
using ECommerceApp.Models;
using ECommerceApp.Services;
using ECommerceApp.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace ECommerceApp.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = Roles.Admin)]
public class ProductController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly CloudinaryService _cloudinary;

    public ProductController(ApplicationDbContext db, CloudinaryService cloudinary)
    {
        _db = db;
        _cloudinary = cloudinary;
    }

    public async Task<IActionResult> Index(string? search, int? categoryId)
    {
        var query = _db.Products
            .Include(p => p.Category)
            .Include(p => p.Vendor)
            .Include(p => p.Images)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(p => p.Name.Contains(search));

        if (categoryId.HasValue)
            query = query.Where(p => p.CategoryId == categoryId);

        ViewBag.Search = search;
        ViewBag.CategoryId = categoryId;
        ViewBag.Categories = new SelectList(await _db.Categories.OrderBy(c => c.Name).ToListAsync(), "Id", "Name");

        return View(await query.OrderByDescending(p => p.CreatedAt).ToListAsync());
    }

    public async Task<IActionResult> Details(int id)
    {
        var product = await _db.Products
            .Include(p => p.Category)
            .Include(p => p.Vendor)
            .Include(p => p.Images)
            .Include(p => p.Reviews).ThenInclude(r => r.Customer)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (product is null) return NotFound();
        return View(product);
    }

    public async Task<IActionResult> Create()
    {
        return View("CreateEdit", new ProductViewModel
        {
            Categories = await GetCategoriesSelectList()
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ProductViewModel vm)
    {
        if (!ModelState.IsValid)
        {
            vm.Categories = await GetCategoriesSelectList();
            return View("CreateEdit", vm);
        }

        // Admin-created products are attributed to admin user
        var adminId = (await _db.Users.FirstAsync(u => u.Email == "admin@ecommerce.com")).Id;

        var product = new Product
        {
            Name = vm.Name,
            Description = vm.Description,
            Price = vm.Price,
            StockQuantity = vm.StockQuantity,
            CategoryId = vm.CategoryId,
            IsActive = vm.IsActive,
            VendorId = adminId
        };
        _db.Products.Add(product);
        await _db.SaveChangesAsync();

        await UploadImages(vm.NewImages, product);

        TempData["Success"] = $"Product \"{product.Name}\" created.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var product = await _db.Products.Include(p => p.Images).FirstOrDefaultAsync(p => p.Id == id);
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
        if (!ModelState.IsValid)
        {
            vm.Categories = await GetCategoriesSelectList();
            vm.ExistingImages = await GetExistingImages(vm.Id);
            return View("CreateEdit", vm);
        }

        var product = await _db.Products.Include(p => p.Images).FirstOrDefaultAsync(p => p.Id == vm.Id);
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
        var image = await _db.ProductImages.FindAsync(id);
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
        var images = await _db.ProductImages.Where(i => i.ProductId == productId).ToListAsync();
        foreach (var img in images) img.IsMain = img.Id == id;
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Edit), new { id = productId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var product = await _db.Products.Include(p => p.Images).FirstOrDefaultAsync(p => p.Id == id);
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
