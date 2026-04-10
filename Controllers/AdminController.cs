using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TechShop.Data;
using TechShop.Models;
using TechShop.DTOs;

namespace TechShop.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "Admin")]
    public class AdminController : ControllerBase
    {
        private readonly UserManager<IdentityUser> _userManager;
        private readonly AuthDbContext _db;

        public AdminController(
            UserManager<IdentityUser> userManager,
            AuthDbContext db)
        {
            _userManager = userManager;
            _db = db;
        }

        [HttpGet("Customers")]
        public async Task<IActionResult> GetCustomers()
        {
            var customers = await _db.Customers
                .AsNoTracking()
                .OrderBy(c => c.Id)
                .Select(c => new
                {
                    c.Id,
                    c.Email
                })
                .ToListAsync();

            return Ok(customers);
        }

        [HttpGet("Products")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> GetAdminProducts([FromQuery] ProductFilterRequest filter)
        {
            var q = _db.Products.AsNoTracking();

            if (filter.Availability == "available") q = q.Where(p => p.IsAvailable);
            else if (filter.Availability == "unavailable") q = q.Where(p => !p.IsAvailable);

            if (!string.IsNullOrWhiteSpace(filter.Search))
            {
                var s = filter.Search.Trim();
                q = q.Where(p => EF.Functions.Like(p.Name, $"{s}%"));
            }

            if (!string.IsNullOrWhiteSpace(filter.Types))
            {
                var typeList = filter.Types.Split(',').Select(t => t.Trim().ToLower()).ToList();
                q = q.Where(p => typeList.Contains(p.Type.ToLower()));
            }

            if (filter.MinPrice.HasValue) q = q.Where(p => p.Price >= filter.MinPrice.Value);
            if (filter.MaxPrice.HasValue) q = q.Where(p => p.Price <= filter.MaxPrice.Value);
            if (filter.SortOrder == "desc") q = q.OrderByDescending(p => p.Price);
            else if (filter.SortOrder == "asc") q = q.OrderBy(p => p.Price);
            else q = q.OrderBy(p => p.Name);

            var products = await q
                .Select(p => new
                {
                    p.Id,
                    p.Name,
                    p.Price,
                    p.Quantity,
                    p.IsAvailable,
                    p.Type
                })
                .ToListAsync();

            return Ok(products);
        }

        [HttpGet("Products/{id}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> GetProductForAdmin(int id)
        {
            var product = await _db.Products
                .AsNoTracking()
                .Where(p => p.Id == id)
                .Select(p => new
                {
                    p.Id,
                    p.Name,
                    p.Price,
                    p.Quantity,
                    p.IsAvailable,
                    p.Type,
                    p.Info
                })
                .SingleOrDefaultAsync();

            if (product == null) return NotFound("Товар не знайдено");

            return Ok(product);
        }

        [HttpGet("Orders")]
        public async Task<IActionResult> GetOrders()
        {
            var orders = await _db.Orders
                .AsNoTracking()
                .ToListAsync();
            return Ok(orders);
        }

        [Authorize(Roles = "Admin")]
        [HttpPatch("Order{id}/Delivered")]
        public async Task<IActionResult> UpdateDelivered(int id, [FromBody] bool isDelivered)
        {
            var order = await _db.Orders.FindAsync(id);
            if (order == null) return NotFound("Order not found");
            if (order.IsDelivered && !isDelivered) return BadRequest("Delivered order cannot be reverted to not delivered");
            if (order.IsDelivered && isDelivered) return Ok("Order already delivered");

            if (!order.IsDelivered && isDelivered)
            {
                order.IsDelivered = true;
                await _db.SaveChangesAsync();
                return Ok("Order marked as delivered");
            }

            return BadRequest("You can only change status from false to true");
        }

        [HttpPost("CreateProduct")]
        public async Task<IActionResult> PostProduct(ProductDto dto)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            var allowedTypes = new[] {"phone", "tablet", "laptop", "earphones","headphones", "mouse", "keyboard", "TV"};

            if (!allowedTypes.Contains(dto.Type))
                return BadRequest("Invalid product type");

            var product = new Product
            {
                Name = dto.Name,
                Quantity = dto.Quantity,
                IsAvailable = dto.IsAvailable,
                Price = dto.Price,
                Type = dto.Type,
                Info = dto.Info,
            };

            _db.Products.Add(product);
            await _db.SaveChangesAsync();
            return Ok("Product created");
        }

        [HttpPatch("{id}/name")]
        public async Task<IActionResult> UpdateName(int id, [FromBody] string name)
        {
            if (string.IsNullOrWhiteSpace(name) || name.Length < 3 || name.Length > 100) return BadRequest("Name must be between 3 and 100 characters");
            var product = await _db.Products.FindAsync(id);
            if (product == null) return NotFound();
            product.Name = name;
            await _db.SaveChangesAsync();
            return Ok(product);
        }

        [HttpPatch("{id}/quantity")]
        public async Task<IActionResult> UpdateQuantity(int id, int quantity)
        {
            if (quantity < 0 || quantity > 1000) return BadRequest("Quantity must be between 0 and 1000");
            var product = await _db.Products.FindAsync(id);
            if (product == null) return NotFound();
            product.Quantity = quantity;
            product.IsAvailable = quantity > 0;
            await _db.SaveChangesAsync();
            return Ok(product);
        }

        [HttpPatch("{id}/availability")]
        public async Task<IActionResult> UpdateAvailability(int id, bool isAvailable)
        {
            var product = await _db.Products.FindAsync(id);
            if (product == null) return NotFound();
            product.IsAvailable = isAvailable;
            await _db.SaveChangesAsync();
            return Ok(product);
        }

        [HttpPatch("{id}/price")]
        public async Task<IActionResult> UpdatePrice(int id, decimal price)
        {
            if (price < 0.01m || price > 999999m) return BadRequest("Invalid price");
            var product = await _db.Products.FindAsync(id);
            if (product == null) return NotFound();
            product.Price = price;
            await _db.SaveChangesAsync();
            return Ok(product);
        }

        [HttpPatch("{id}/info")]
        public async Task<IActionResult> UpdateInfo(int id, string info)
        {
            var product = await _db.Products.FindAsync(id);
            if (product == null) return NotFound();
            if (info == null) return BadRequest("Empty information");
            product.Info = info;
            await _db.SaveChangesAsync();
            return Ok(product);
        }

        [HttpDelete("{id}/delete")]
        public async Task<IActionResult> DeleteProduct(int id) {
            var product = await _db.Products.FindAsync(id);
            if (product == null) return NotFound();
            _db.Products.Remove(product);
            await _db.SaveChangesAsync();
            return Ok("Product deleted");
        }
    }
}