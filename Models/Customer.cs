using System.ComponentModel.DataAnnotations;

namespace TechShop.Models
{
    public class Customer
    {
        [Key]
        public int Id { get; set; }

        [Required, EmailAddress]
        public string Email { get; set; } = null!;

        public List<Order> Orders { get; set; } = new();
    }
}
