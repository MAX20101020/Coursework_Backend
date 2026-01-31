using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TechShop.Data;
using TechShop.DTOs;
using TechShop.Models;
using TechShop.Services;
using TechShop.Services.Interface;

namespace TechShop.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly ILogger<AuthController> _logger;

        private readonly UserManager<IdentityUser> _userManager;
        private readonly ITokenService _tokenService;
        private readonly AuthDbContext _db;

        public AuthController(
            ILogger<AuthController> logger,
            UserManager<IdentityUser> userManager,
            ITokenService tokenService,
            AuthDbContext db)
        {
            _logger = logger;
            _userManager = userManager;
            _tokenService = tokenService;
            _db = db;
        }

        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] RegisterDto registerDto)
        {
            if (string.IsNullOrWhiteSpace(registerDto.Email) || string.IsNullOrWhiteSpace(registerDto.Password))
                return BadRequest(new { Message = "Email and password are required" });

            var email = registerDto.Email.Trim();

            var identityUser = new IdentityUser
            {
                Email = email,
                UserName = email,
            };

            var createResult = await _userManager.CreateAsync(identityUser, registerDto.Password);
            if (!createResult.Succeeded)
            {
                return BadRequest(new
                {
                    Message = "User registration failed!",
                    Errors = createResult.Errors.Select(e => e.Description)
                });
            }

            var roles = (registerDto.Roles ?? Array.Empty<string>())
                .Where(r => !string.IsNullOrWhiteSpace(r))
                .Select(r => r.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            if (roles.Length > 0)
            {
                var roleResult = await _userManager.AddToRolesAsync(identityUser, roles);
                if (!roleResult.Succeeded)
                {
                    await _userManager.DeleteAsync(identityUser);

                    return BadRequest(new
                    {
                        Message = "User created but cannot assign specified role(s)!",
                        Errors = roleResult.Errors.Select(e => e.Description)
                    });
                }
            }

            if (roles.Contains("Customer", StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    var exists = await _db.Customers.AnyAsync(c => c.Email == email);
                    if (!exists)
                    {
                        _db.Customers.Add(new Customer { Email = email });
                        await _db.SaveChangesAsync();
                    }
                }
                catch (Exception ex)
                {
                    await _userManager.DeleteAsync(identityUser);
                    return StatusCode(500, new { Message = "Customer profile creation failed", Error = ex.Message });
                }
            }

            return Ok(new { Message = "User registered successfully! Try logging in." });
        }


        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginDto loginDto)
        {
            var identityUser = await _userManager.FindByNameAsync(loginDto.Username);
            if (identityUser != null)
            {
                var isPasswordValid = await _userManager.CheckPasswordAsync(identityUser, loginDto.Password);
                if (isPasswordValid)
                {
                    //Create token along with claims with roles
                    var roles = await _userManager.GetRolesAsync(identityUser);
                    if (roles != null && roles.Count > 0)
                    {

                        var token = _tokenService.CreateJWTTokenAsync(identityUser, roles);
                        return Ok(new { Message = "Login successful", Token = token });
                    }

                    return Unauthorized(new { Message = "User has no roles assigned contact admin" });

                }
                return Unauthorized(new { Message = "Invalid password" });
            }

            return Unauthorized(new { Message = "Invalid username" });
        }
    }
}