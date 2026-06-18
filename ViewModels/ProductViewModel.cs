using System.ComponentModel.DataAnnotations;
using ECommerceApp.Models;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace ECommerceApp.ViewModels;

public class ProductViewModel
{
    public int Id { get; set; }

    [Required, MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    [Required, Range(0.01, 999999)]
    [DataType(DataType.Currency)]
    public decimal Price { get; set; }

    [Required, Range(0, 99999)]
    [Display(Name = "Stock Quantity")]
    public int StockQuantity { get; set; }

    [Required]
    [Display(Name = "Category")]
    public int CategoryId { get; set; }

    [Display(Name = "Active")]
    public bool IsActive { get; set; } = true;

    [Display(Name = "Product Images")]
    public List<IFormFile> NewImages { get; set; } = new();

    // Populated on Edit — existing images already on Cloudinary
    public List<ProductImageViewModel> ExistingImages { get; set; } = new();

    // For dropdowns
    public SelectList? Categories { get; set; }
}

public class ProductImageViewModel
{
    public int Id { get; set; }
    public string ImageUrl { get; set; } = string.Empty;
    public string PublicId { get; set; } = string.Empty;
    public bool IsMain { get; set; }
}
