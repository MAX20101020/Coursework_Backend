using Microsoft.AspNetCore.Identity;

namespace TechShop.Services.Interface
{
    public interface ITokenService
    {
        string CreateJWTTokenAsync(IdentityUser user, IList<string> roles);
    }
}