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
public class PromotionController : Controller
{
    private readonly ApplicationDbContext _db;
    public PromotionController(ApplicationDbContext db) => _db = db;

    public async Task<IActionResult> Index()
    {
        var promos = await _db.Promotions
            .Include(p => p.Category)
            .OrderByDescending(p => p.StartDate)
            .ToListAsync();
        return View(promos);
    }

    public async Task<IActionResult> Create()
        => View("CreateEdit", new PromotionViewModel
        {
            Categories = await GetCategoriesSelectList()
        });

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(PromotionViewModel vm)
    {
        if (vm.EndDate <= vm.StartDate)
            ModelState.AddModelError("EndDate", "End date must be after start date.");

        if (await _db.Promotions.AnyAsync(p => p.Code == vm.Code.ToUpper()))
            ModelState.AddModelError("Code", "This code is already in use.");

        if (!ModelState.IsValid)
        {
            vm.Categories = await GetCategoriesSelectList();
            return View("CreateEdit", vm);
        }

        _db.Promotions.Add(new Promotion
        {
            Name = vm.Name,
            Code = vm.Code.ToUpper(),
            DiscountPercentage = vm.DiscountPercentage,
            StartDate = vm.StartDate,
            EndDate = vm.EndDate,
            UsageLimit = vm.UsageLimit,
            IsActive = vm.IsActive,
            CategoryId = vm.CategoryId
        });
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Promotion \"{vm.Name}\" created.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var promo = await _db.Promotions.FindAsync(id);
        if (promo is null) return NotFound();

        return View("CreateEdit", new PromotionViewModel
        {
            Id = promo.Id,
            Name = promo.Name,
            Code = promo.Code,
            DiscountPercentage = promo.DiscountPercentage,
            StartDate = promo.StartDate,
            EndDate = promo.EndDate,
            UsageLimit = promo.UsageLimit,
            IsActive = promo.IsActive,
            CategoryId = promo.CategoryId,
            Categories = await GetCategoriesSelectList()
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(PromotionViewModel vm)
    {
        if (vm.EndDate <= vm.StartDate)
            ModelState.AddModelError("EndDate", "End date must be after start date.");

        if (await _db.Promotions.AnyAsync(p => p.Code == vm.Code.ToUpper() && p.Id != vm.Id))
            ModelState.AddModelError("Code", "This code is already in use.");

        if (!ModelState.IsValid)
        {
            vm.Categories = await GetCategoriesSelectList();
            return View("CreateEdit", vm);
        }

        var promo = await _db.Promotions.FindAsync(vm.Id);
        if (promo is null) return NotFound();

        promo.Name = vm.Name;
        promo.Code = vm.Code.ToUpper();
        promo.DiscountPercentage = vm.DiscountPercentage;
        promo.StartDate = vm.StartDate;
        promo.EndDate = vm.EndDate;
        promo.UsageLimit = vm.UsageLimit;
        promo.IsActive = vm.IsActive;
        promo.CategoryId = vm.CategoryId;
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Promotion \"{promo.Name}\" updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var promo = await _db.Promotions.FindAsync(id);
        if (promo is not null)
        {
            _db.Promotions.Remove(promo);
            await _db.SaveChangesAsync();
            TempData["Success"] = "Promotion deleted.";
        }
        return RedirectToAction(nameof(Index));
    }

    private async Task<SelectList> GetCategoriesSelectList() =>
        new SelectList(await _db.Categories.OrderBy(c => c.Name).ToListAsync(), "Id", "Name");
}
