using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace ECommerceApp.ViewModels;

public class CategoryViewModel
{
    public int Id { get; set; }

    [Required, MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    [Display(Name = "Parent Category")]
    public int? ParentCategoryId { get; set; }

    public SelectList? ParentCategories { get; set; }
}
