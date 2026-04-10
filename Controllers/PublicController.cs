using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TechShop.Data;
using TechShop.DTOs;

namespace TechShop.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class PublicController : ControllerBase
    {
        private readonly UserManager<IdentityUser> _userManager;
        private readonly AuthDbContext _db;

        public PublicController(
            UserManager<IdentityUser> userManager,
            AuthDbContext db)
        {
            _userManager = userManager;
            _db = db;
        }

        [HttpGet("Products")]
        public async Task<IActionResult> GetProducts([FromQuery] ProductFilterRequest filter)
        {
            var q = _db.Products.AsNoTracking();
            q = q.Where(p => p.IsAvailable && p.Quantity > 0);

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
                    p.Type
                })
                .ToListAsync();

            return Ok(products);
        }

        [HttpGet("Products/{id}")]
        public async Task<IActionResult> GetProduct(int id)
        {
            var product = await _db.Products
                .AsNoTracking()
                .Where(p => p.Id == id && p.IsAvailable && p.Quantity > 0)
                .Select(p => new
                {
                    p.Id,
                    p.Name,
                    p.Price,
                    p.Quantity,
                    p.Type,
                    p.Info
                })
                .SingleOrDefaultAsync();

            if (product == null) return NotFound("Товар не знайдено або він недоступний");

            return Ok(product);
        }
    }
}
