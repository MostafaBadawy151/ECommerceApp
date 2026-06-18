# ShopHub – E-Commerce App: Step-by-Step Build Guide

## Project Overview

**ShopHub** is a full-featured ASP.NET Core 8 MVC e-commerce application.

| Technology | Usage |
|---|---|
| ASP.NET Core 8 MVC | Web framework |
| Entity Framework Core 8 | ORM + Code-First migrations |
| SQL Server (LocalDB) | Database |
| ASP.NET Core Identity | Authentication & Authorization |
| Cloudinary | Product image storage |
| Stripe | Payment processing |
| Bootstrap 5 + Bootstrap Icons | UI |

### Three Roles
- **Admin** – manages everything (categories, products, vendors, promotions, orders)
- **Vendor** – sells products (requires Admin approval)
- **Customer** – shops, reviews, wishlists, checks out

---

## Step 1 – Project Setup & Data Models

### 1.1 Create the Project
```
dotnet new mvc -n ECommerceApp
```

### 1.2 Install NuGet Packages
```
dotnet add package Microsoft.EntityFrameworkCore.SqlServer --version 8.0.0
dotnet add package Microsoft.EntityFrameworkCore.Tools --version 8.0.0
dotnet add package Microsoft.AspNetCore.Identity.EntityFrameworkCore --version 8.0.0
dotnet add package CloudinaryDotNet --version 1.26.2
dotnet add package Stripe.net --version 46.2.1
```


### 1.3 Create Models

**`Models/ApplicationUser.cs`** – extends `IdentityUser`
```csharp
public class ApplicationUser : IdentityUser
{
    public string FirstName { get; set; }
    public string LastName  { get; set; }
    public string? Address  { get; set; }
    public VendorStatus VendorStatus { get; set; } = VendorStatus.NotApplicable;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    // Navigation: Products, Reviews, WishlistItems, Cart, Orders
}
public enum VendorStatus { NotApplicable, Pending, Approved, Rejected }
```

**Other models created:**
- `Category` – Id, Name, Description, ParentCategoryId (self-referencing tree)
- `Product` – Id, Name, Description, Price, StockQuantity, IsActive, CreatedAt, CategoryId, VendorId
- `ProductImage` – Id, ImageUrl, PublicId (Cloudinary), IsMain, ProductId
- `Review` – Id, Rating (1–5), Comment, CreatedAt, ProductId, CustomerId
- `Cart` + `CartItem` – one Cart per Customer, CartItems with quantity
- `WishlistItem` – ProductId + CustomerId (unique pair)
- `Promotion` – Name, Code (unique), DiscountPercentage, StartDate, EndDate, UsageLimit, UsageCount, CategoryId (optional)
- `Order` + `OrderItem` – SubTotal, DiscountAmount, Total, ShippingAddress, Status, StripeSessionId
- `OrderStatus` enum: Pending, Processing, Shipped, Delivered, Cancelled

### 1.4 Create DbContext

**`Data/ApplicationDbContext.cs`** extends `IdentityDbContext<ApplicationUser>`

Key configurations in `OnModelCreating`:
- One Cart per Customer → unique index on `Cart.CustomerId`
- One Review per Customer+Product → unique composite index
- One WishlistItem per Customer+Product → unique composite index
- Unique index on `Promotion.Code`
- Cascade delete rules (Restrict where needed to avoid cycles)

### 1.5 Configure `appsettings.json`
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=.;Database=ECommerceDb;..."
  },
  "Cloudinary": { "CloudName": "...", "ApiKey": "...", "ApiSecret": "..." },
  "Stripe":     { "PublishableKey": "...", "SecretKey": "...", "WebhookSecret": "..." }
}
```

### 1.6 Configure `Program.cs`
- `AddDbContext` with SQL Server
- `AddIdentity<ApplicationUser, IdentityRole>` with password rules
- Cookie login/access-denied paths
- `AddSingleton<CloudinaryService>`
- `StripeConfiguration.ApiKey` from config
- `db.Database.Migrate()` + `DbSeeder.SeedAsync()` on startup
- Area route + default route

### 1.7 Create Initial Migration
```
dotnet ef migrations add InitialCreate
dotnet ef database update
```

---

## Step 2 – Identity: Roles, Seeding & Auth Controllers

### 2.1 Roles Constant Class
**`Data/Roles.cs`**
```csharp
public static class Roles
{
    public const string Admin    = "Admin";
    public const string Vendor   = "Vendor";
    public const string Customer = "Customer";
}
```

### 2.2 Database Seeder
**`Data/DbSeeder.cs`**
- Seeds 3 roles (Admin, Vendor, Customer)
- Seeds admin user: `admin@ecommerce.com` / `Admin@123`

### 2.3 AccountController
Key actions:
- **Register** – Customer signs in immediately; Vendor set to `Pending` (no sign-in)
- **Login** – redirects by role: Admin→Admin Dashboard, Vendor→check approval status, Customer→Home
- **Logout**, **AccessDenied**, **PendingApproval**

### 2.4 Views
- `Register.cshtml` – radio buttons for Customer vs Vendor role
- `Login.cshtml` – email, password, remember me
- `AccessDenied.cshtml`, `PendingApproval.cshtml`

---

## Step 3 – Shop (Product Listing & Detail)

### 3.1 ShopController
**`Index`** – paginated product grid (12/page) with:
- Full-text search (Name + Description)
- Category filter (includes sub-categories automatically)
- Price range (min/max)
- Sort: Newest, Price Low→High, Price High→Low, Name A–Z

**`Details`** – single product with:
- Image gallery with thumbnail switcher
- Star rating summary
- Add to Cart / Wishlist buttons (Customer only)
- Reviews section with write-review form
- Related products (same category, max 4)

### 3.2 ViewModels
- `ShopViewModel` – Products, Categories, Search, CategoryId, MinPrice, MaxPrice, SortBy, Page, TotalPages, TotalCount
- `CartItemViewModel`, `CartViewModel` (with discount calculation)

### 3.3 Views
- `Shop/Index.cshtml` – sidebar filters + product card grid + pagination
- `Shop/Details.cshtml` – full product detail, interactive star picker (JS), review cards

---

## Step 4 – Vendor Area

### 4.1 Area Setup
Create folder structure: `Areas/Vendor/Controllers/`, `Areas/Vendor/Views/`

**`Areas/Vendor/Views/Shared/_VendorLayout.cshtml`** – blue sidebar layout

### 4.2 VendorController Access Guard
Every Vendor controller checks `VendorStatus == Approved`:
```csharp
[Area("Vendor")]
[Authorize(Roles = Roles.Vendor)]
```

### 4.3 Vendor/ProductController
Full CRUD scoped to the logged-in vendor's products:
- `Index` – list own products
- `Create` / `Edit` – with Cloudinary image upload
- `Delete` – deletes images from Cloudinary then removes product
- `UploadImages`, `DeleteImage`, `SetMainImage`

### 4.4 Vendor/DashboardController
Stats: TotalProducts, TotalOrders, TotalRevenue, LowStock (< 5 units)

### 4.5 CloudinaryService
**`Services/CloudinaryService.cs`**
- `UploadImageAsync(file, folder)` → returns `(Url, PublicId)`
- `DeleteImageAsync(publicId)`
- **Graceful fallback**: if Cloudinary credentials not configured, saves files locally to `wwwroot/uploads/`

---

## Step 5 – Admin Area

### 5.1 Admin Layout
**`Areas/Admin/Views/Shared/_AdminLayout.cshtml`** – dark sidebar with links to all sections

### 5.2 Admin/CategoryController
- Full CRUD for categories
- Parent category dropdown (excludes self on Edit to prevent circular reference)
- Sub-category display in index table

### 5.3 Admin/ProductController
- Full CRUD for all products (admin-created products attributed to admin user)
- Image management: upload multiple, delete individual, set main image

### 5.4 Admin/VendorController
- List pending/all vendor applications
- **Approve** – sets `VendorStatus = Approved`
- **Reject** – sets `VendorStatus = Rejected`

### 5.5 Admin/PromotionController
Full CRUD for promotional discounts:
- Percentage-based discount (1–100%)
- Optional category scope (site-wide or category-specific)
- Unique code (stored uppercase), date range, usage limit

### 5.6 Admin/DashboardController
Stats: TotalProducts, TotalOrders, TotalCustomers, PendingVendors, TotalRevenue

### 5.7 Migration for Promotions
```
dotnet ef migrations add AddCartPromotionSupport
dotnet ef database update
```
Added: `Promotion.Code`, `Cart.AppliedPromotionId`, unique index on Code

---

## Step 6 – Cart, Wishlist & Promotions

### 6.1 CartController
- `Index` – show cart with promo discount applied
- `Add` – caps quantity at stock level
- `UpdateQuantity` – quantity ≤ 0 removes the item
- `Remove`, `Clear`
- `ApplyPromotion` – validates: active, date range, usage limit, category match
- `RemovePromotion`

### 6.2 WishlistController
- `Index`, `Toggle` (add or remove, redirects back to referring page)
- `Remove`, `MoveToCart`, `Clear`

### 6.3 CartViewModel Discount Logic
```csharp
public decimal DiscountAmount
{
    get {
        if (AppliedPromotion is null) return 0;
        var eligibleItems = AppliedPromotion.CategoryId.HasValue
            ? Items.Where(i => i.CategoryId == AppliedPromotion.CategoryId)
            : Items;
        return Math.Round(
            eligibleItems.Sum(i => i.LineTotal) * AppliedPromotion.DiscountPercentage / 100, 2);
    }
}
```

### 6.4 NavCountsViewComponent
**`ViewComponents/NavCountsViewComponent.cs`** – queries cart item count + wishlist count for the navbar badges, rendered via `Views/Shared/Components/NavCounts/Default.cshtml`

---

## Step 7 – Stripe Checkout & Orders

### 7.1 CheckoutViewModel
Holds shipping address fields + `CartViewModel` snapshot. `FormattedAddress` computed property combines all fields.

### 7.2 CheckoutController Flow
```
GET  /Checkout        → show shipping form + order summary
POST /Checkout/PlaceOrder →
    1. Create Order + OrderItems in DB
    2. Create Stripe Checkout Session (hosted payment page)
    3. Redirect user to Stripe
GET  /Checkout/Success → verify payment, call FulfillOrderAsync
GET  /Checkout/Cancel  → delete Pending order, redirect to cart
POST /Checkout/Webhook → Stripe sends checkout.session.completed event
```

**`FulfillOrderAsync`:**
1. Set `Order.Status = Processing`
2. Deduct stock from each product
3. Increment `Promotion.UsageCount`
4. Clear the cart

**Demo mode:** if Stripe keys are not configured, a `StripeException` is caught and the order is fulfilled immediately with a `TempData["Info"]` message.

### 7.3 Stripe Line Items with Discount
Discount is applied per-item proportionally:
```csharp
if (promo.CategoryId is null || promo.CategoryId == item.CategoryId)
    unitPrice = Math.Round(unitPrice * (1 - promo.DiscountPercentage / 100m), 2);
```

### 7.4 Order Controllers
- **`OrdersController`** (Customer) – own order history + detail
- **`Admin/OrderController`** – all orders, status filter, `UpdateStatus` POST
- **`Vendor/OrderController`** – orders containing vendor's products only

### 7.5 Order Views (6 views)
Customer: Index (table), Details (items + summary + address)
Admin: Index (with status filter tabs), Details (items + UpdateStatus form)
Vendor: Index (shows own revenue per order), Details (own items only)

---

## Step 8 – Account Profile & Password Change

### 8.1 ViewModels
- `ProfileViewModel` – FirstName, LastName, Address, Phone
- `ChangePasswordViewModel` – CurrentPassword, NewPassword (min 6), ConfirmPassword

### 8.2 AccountController Additions
```csharp
// GET/POST /Account/Profile
[Authorize]
public async Task<IActionResult> Profile() { ... }
public async Task<IActionResult> Profile(ProfileViewModel model) { ... }

// GET/POST /Account/ChangePassword
[Authorize]
public IActionResult ChangePassword() { ... }
public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
{
    // calls UserManager.ChangePasswordAsync
    // then SignInManager.RefreshSignInAsync to update the cookie
}
```

### 8.3 Views
- `Profile.cshtml` – avatar, editable name/phone/address, "Change Password" link
- `ChangePassword.cshtml` – simple form with validation

---

## Step 9 – Home Page & Layout Fixes

### 9.1 HomeController Enhanced
Queries DB to pass to view:
- **FeaturedProducts** – newest 8 active in-stock products
- **TopCategories** – top-level categories (max 6)
- **TotalProducts**, **TotalVendors** – live counts for hero stats

### 9.2 Home/Index.cshtml Sections
1. **Hero** – headline, live product/vendor count, Browse + Sell CTAs
2. **Feature pillars** – Secure Payments, Fast Shipping, Trusted Reviews
3. **Shop by Category** – clickable category grid
4. **New Arrivals** – 8 product cards with ratings
5. **Vendor CTA** – banner for unauthenticated users

### 9.3 Layout Alert Fix
Added `TempData["Info"]` (blue) and `TempData["Warning"]` (yellow) to `_Layout.cshtml`.
Previously only `Success` and `Error` were displayed — vendor registration message was silently lost.

---

## Step 10 – Final Polish & 404 Handling

### 10.1 Sort Dropdown Fix
`selected="@(bool)"` renders `selected="False"` which HTML treats as selected (attribute
presence = selected, value is ignored). Fixed with `@if/else` blocks:
```cshtml
@if (activeSortBy == "newest") { <option value="newest" selected>Newest</option> }
else                           { <option value="newest">Newest</option> }
```

### 10.2 Custom 404 Page
**`Program.cs`:**
```csharp
app.UseStatusCodePagesWithReExecute("/Home/StatusCode/{0}");
```

**`HomeController`:**
```csharp
[Route("Home/StatusCode/{code:int}")]
public IActionResult HandleStatusCode(int code)
    => code == 404 ? View("NotFound") : View("Error", ...);
```

**`Views/Home/NotFound.cshtml`** – large "404", Go Home + Browse Shop buttons

### 10.3 CSS Utilities Added (`wwwroot/css/site.css`)
- `.card-hover` – lift on hover
- `.img-zoom` – scale on hover
- `.product-title` – 2-line clamp for overflow
- `.star-btn` – scale animation on hover

---

## Key Design Decisions

| Decision | Reason |
|---|---|
| Project-level `NuGet.config` with `<clear />` | Bypasses private Azure DevOps feed that caused 401 errors |
| `VendorStatus` enum on `ApplicationUser` | Cleaner than a separate Vendor table for a small app |
| `OrderItem.VendorId` denormalized | Snapshot at purchase time — vendor can be deleted later without losing order history |
| `OrderItem.UnitPrice` denormalized | Snapshot of price — price changes don't affect historical orders |
| Stripe hosted checkout (redirect) | Simpler than Stripe.js — PCI compliance is handled by Stripe |
| Stripe + Success redirect + Webhook | Dual fulfillment path: Success for immediate redirect, Webhook as reliable fallback |
| Cloudinary local fallback | App works fully without Cloudinary credentials for development/demo |
| `FulfillOrderAsync` checks `Status == Pending` | Idempotent — prevents double-fulfillment if both Success and Webhook fire |

---

## Running the App

```
dotnet run
```

The app will:
1. Apply any pending EF migrations automatically
2. Seed 3 roles (Admin, Vendor, Customer)
3. Seed the admin user

**Admin login:**
- Email: `admin@ecommerce.com`
- Password: `Admin@123`

**To use real Cloudinary** – replace placeholders in `appsettings.json`:
```json
"Cloudinary": {
  "CloudName": "your-cloud-name",
  "ApiKey":    "your-api-key",
  "ApiSecret": "your-api-secret"
}
```

**To use real Stripe** – replace placeholders and set up a webhook:
```json
"Stripe": {
  "PublishableKey": "pk_test_...",
  "SecretKey":      "sk_test_...",
  "WebhookSecret":  "whsec_..."
}
```
Webhook endpoint: `POST /Checkout/Webhook`
