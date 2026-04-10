using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TechShop.Models
{
    public class Product
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MinLength(3)]
        [MaxLength(100)]
        public string Name { get; set; } = "product";

        [Required]
        [Range(0, 1000)]
        public int Quantity { get; set; } = 0;

        [Required]
        public bool IsAvailable { get; set; } = false;

        [Column(TypeName = "decimal(18,2)")]
        [Range(0.01, 999999)]
        public decimal Price { get; set; } = 1;

        public string Type { get; set; } = "phone";
        public string Info { get; set; } = "Інформації немає";

        public List<OrderItem> OrderItems { get; set; } = new();
    }
}