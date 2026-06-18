using ECommerceApp.Models;

namespace ECommerceApp.ViewModels;

public class CartViewModel
{
    public List<CartItemViewModel> Items { get; set; } = new();
    public Promotion? AppliedPromotion { get; set; }
    public string? PromoError { get; set; }

    public decimal SubTotal => Items.Sum(i => i.LineTotal);

    public decimal DiscountAmount
    {
        get
        {
            if (AppliedPromotion is null) return 0;

            // Category-specific: only discount items in that category
            if (AppliedPromotion.CategoryId.HasValue)
            {
                var applicable = Items
                    .Where(i => i.CategoryId == AppliedPromotion.CategoryId)
                    .Sum(i => i.LineTotal);
                return Math.Round(applicable * AppliedPromotion.DiscountPercentage / 100, 2);
            }

            // Site-wide
            return Math.Round(SubTotal * AppliedPromotion.DiscountPercentage / 100, 2);
        }
    }

    public decimal Total => Math.Max(0, SubTotal - DiscountAmount);
}

public class CartItemViewModel
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public int CategoryId { get; set; }
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public int MaxQuantity { get; set; }
    public decimal LineTotal => UnitPrice * Quantity;
}
