namespace TechShop.DTOs
{
    public class ProductFilterRequest
    {
        public string? Search { get; set; }
        public string? Types { get; set; }
        public decimal? MinPrice { get; set; }
        public decimal? MaxPrice { get; set; }
        public string? SortOrder { get; set; }
        public string? Availability { get; set; }
    }
}
