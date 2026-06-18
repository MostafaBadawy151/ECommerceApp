using ECommerceApp.Data;
using ECommerceApp.Models;
using ECommerceApp.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace ECommerceApp.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = Roles.Admin)]
public class CategoryController : Controller
{
    private readonly ApplicationDbContext _db;

    public CategoryController(ApplicationDbContext db) => _db = db;

    public async Task<IActionResult> Index()
    {
        var categories = await _db.Categories
            .Include(c => c.ParentCategory)
            .Include(c => c.SubCategories)
            .OrderBy(c => c.ParentCategoryId)
            .ThenBy(c => c.Name)
            .ToListAsync();
        return View(categories);
    }

    // GET
    public async Task<IActionResult> Create()
    {
        var vm = new CategoryViewModel
        {
            ParentCategories = await GetParentCategoriesSelectList(null)
        };
        return View("CreateEdit", vm);
    }

    // POST
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CategoryViewModel vm)
    {
        if (!ModelState.IsValid)
        {
            vm.ParentCategories = await GetParentCategoriesSelectList(null);
            return View("CreateEdit", vm);
        }

        _db.Categories.Add(new Category
        {
            Name = vm.Name,
            Description = vm.Description,
            ParentCategoryId = vm.ParentCategoryId
        });
        await _db.SaveChangesAsync();
        TempData["Success"] = "Category created.";
        return RedirectToAction(nameof(Index));
    }

    // GET
    public async Task<IActionResult> Edit(int id)
    {
        var category = await _db.Categories.FindAsync(id);
        if (category is null) return NotFound();

        return View("CreateEdit", new CategoryViewModel
        {
            Id = category.Id,
            Name = category.Name,
            Description = category.Description,
            ParentCategoryId = category.ParentCategoryId,
            ParentCategories = await GetParentCategoriesSelectList(id)
        });
    }

    // POST
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(CategoryViewModel vm)
    {
        if (!ModelState.IsValid)
        {
            vm.ParentCategories = await GetParentCategoriesSelectList(vm.Id);
            return View("CreateEdit", vm);
        }

        var category = await _db.Categories.FindAsync(vm.Id);
        if (category is null) return NotFound();

        category.Name = vm.Name;
        category.Description = vm.Description;
        category.ParentCategoryId = vm.ParentCategoryId;
        await _db.SaveChangesAsync();
        TempData["Success"] = "Category updated.";
        return RedirectToAction(nameof(Index));
    }

    // POST
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var category = await _db.Categories
            .Include(c => c.SubCategories)
            .Include(c => c.Products)
            .FirstOrDefaultAsync(c => c.Id == id);

        if (category is null) return NotFound();

        if (category.SubCategories.Any() || category.Products.Any())
        {
            TempData["Error"] = "Cannot delete category with sub-categories or products.";
            return RedirectToAction(nameof(Index));
        }

        _db.Categories.Remove(category);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Category deleted.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<SelectList> GetParentCategoriesSelectList(int? excludeId)
    {
        var categories = await _db.Categories
            .Where(c => c.ParentCategoryId == null && (excludeId == null || c.Id != excludeId))
            .OrderBy(c => c.Name)
            .ToListAsync();
        return new SelectList(categories, "Id", "Name");
    }
}
