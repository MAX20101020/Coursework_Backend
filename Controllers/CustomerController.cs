using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Principal;
using TechShop.Data;
using TechShop.DTOs;
using TechShop.Models;
using static System.Net.Mime.MediaTypeNames;

namespace TechShop.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "Customer")]
    public class CustomerController : ControllerBase
    {
        private readonly UserManager<IdentityUser> _userManager;
        private readonly AuthDbContext _db;

        public CustomerController(
            UserManager<IdentityUser> userManager,
            AuthDbContext db)
        {
            _userManager = userManager;
            _db = db;
        }

        [HttpGet("Products")]
        public async Task<IActionResult> GetProducts([FromQuery] string? search)
        {
            var q = _db.Products.AsNoTracking();

            // только доступные
            q = q.Where(p => p.IsAvailable && p.Quantity > 0);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim();

                q = q.Where(p =>
                    EF.Functions.Like(p.Name, $"{s}%")
                );
            }

            var products = await q
                .OrderBy(p => p.Name)
                .Select(p => new
                {
                    p.Id,
                    p.Name,
                    p.Price,
                    p.Quantity
                })
                .ToListAsync();

            return Ok(products);
        }

        [HttpPost("orders")]
        public async Task<IActionResult> CreateOrder([FromBody] CreateOrderRequest request)
        {
            if (request?.Items == null || request.Items.Count == 0) return BadRequest(new { Message = "Order items are required" });

            var identityUser = await _userManager.GetUserAsync(User);
            if (identityUser == null)
                return Unauthorized(new { Message = "User not found in identity" });

            var email = identityUser.Email ?? identityUser.UserName;
            if (string.IsNullOrWhiteSpace(email))
                return Unauthorized(new { Message = "User has no email/username" });

            var customer = await _db.Customers.SingleOrDefaultAsync(c => c.Email == email);
            if (customer == null)
                return BadRequest(new { Message = "Customer profile not found in Customers table" });

            var items = request.Items
                .Where(i => i.ProductId > 0 && i.Quantity > 0)
                .GroupBy(i => i.ProductId)
                .Select(g => new { ProductId = g.Key, Quantity = g.Sum(x => x.Quantity) })
                .ToList();

            if (items.Count == 0)  return BadRequest("Products are invalid");

            await using var tx = await _db.Database.BeginTransactionAsync();
            var productIds = items.Select(i => i.ProductId).ToList();
            var products = await _db.Products
                .Where(p => productIds.Contains(p.Id))
                .ToListAsync();

            if (products.Count != productIds.Count) return BadRequest("Some products not found");

            foreach (var it in items)
            {
                var p = products.Single(x => x.Id == it.ProductId);

                if (!p.IsAvailable) return BadRequest($"Product '{p.Name}' is not available");
                if (p.Quantity < it.Quantity) return BadRequest($"Not enough stock for '{p.Name}'. Available: {p.Quantity}");
            }

            var order = new Order
            {
                CustomerId = customer.Id,
                CreatedAt = DateTime.UtcNow,
                Items = new List<OrderItem>()
            };

            decimal total = 0m;

            foreach (var it in items)
            {
                var p = products.Single(x => x.Id == it.ProductId);

                var unitPrice = p.Price;
                total += unitPrice * it.Quantity;

                order.Items.Add(new OrderItem
                {
                    ProductId = p.Id,
                    Quantity = it.Quantity,
                    UnitPrice = unitPrice
                });
                p.Quantity -= it.Quantity;
                p.IsAvailable = p.Quantity > 0;
            }

            order.TotalPrice = total;
            _db.Orders.Add(order);
            await _db.SaveChangesAsync();

            await tx.CommitAsync();

            return Ok("Your order added");
        }

        [HttpGet("orders")]
        public async Task<IActionResult> GetMyOrders()
        {
            var identityUser = await _userManager.GetUserAsync(User);
            if (identityUser == null) return Unauthorized("User not found in identity");

            var email = identityUser.Email ?? identityUser.UserName;
            if (string.IsNullOrWhiteSpace(email)) return Unauthorized("User has no email");

            var customerId = await _db.Customers
                .Where(c => c.Email == email)
                .Select(c => c.Id)
                .SingleOrDefaultAsync();

            if (customerId == 0) return NotFound("Customer not found");

            var orders = await _db.Orders
                .AsNoTracking()
                .Where(o => o.CustomerId == customerId)
                .OrderByDescending(o => o.CreatedAt)
                .Select(o => new
                {
                    o.Id,
                    o.CreatedAt,
                    o.TotalPrice,
                    o.IsDelivered
                })
                .ToListAsync();

            return Ok(orders);
        }

        [HttpGet("orders/{id}")]
        public async Task<IActionResult> GetMyOrder(int id)
        {
            var identityUser = await _userManager.GetUserAsync(User);
            if (identityUser == null) return Unauthorized("User not found in identity");

            var email = identityUser.Email ?? identityUser.UserName;
            if (string.IsNullOrWhiteSpace(email)) return Unauthorized("User has no email");

            var customerId = await _db.Customers
                .Where(c => c.Email == email)
                .Select(c => c.Id)
                .SingleOrDefaultAsync();

            if (customerId == 0) return NotFound("Customer not found");

            var order = await _db.Orders
                .AsNoTracking()
                .Where(o => o.Id == id && o.CustomerId == customerId)
                .Select(o => new
                {
                    o.Id,
                    o.CreatedAt,
                    o.TotalPrice,
                    o.IsDelivered,
                    Items = o.Items.Select(i => new
                    {
                        i.ProductId,
                        ProductName = i.Product.Name,
                        i.Quantity,
                        i.UnitPrice
                    })
                })
                .SingleOrDefaultAsync();

            if (order == null) return NotFound("Order not found");

            return Ok(order);
        }
    }
}