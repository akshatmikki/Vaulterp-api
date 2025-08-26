namespace vaulterpAPI.Models.Asset
{
    public class AssetServiceRecordDto
    {
        public int Id { get; set; }
        public int AssetId { get; set; }
        public string? ServiceDate { get; set; }          // formatted yyyy-MM-dd
        public string? NextServiceDate { get; set; }      // formatted yyyy-MM-dd
        public string? Image { get; set; }                // Base64 string
        public string? Remark { get; set; }
        public string? ServiceDoc { get; set; }           // Base64 string
        public int ServiceCost { get; set; }
        public string? ServicedBy { get; set; }
        public string? ApprovedBy { get; set; }
        public string? CreatedBy { get; set; }
    }

    public class AssetServiceRecordForm
    {
        public int AssetId { get; set; }
        public DateTime? ServiceDate { get; set; }
        public DateTime? NextServiceDate { get; set; }
        public string Remark { get; set; }
        public int ServiceCost { get; set; }
        public string ServicedBy { get; set; }
        public string ApprovedBy { get; set; }
        public string CreatedBy { get; set; }
        public IFormFile Image { get; set; }
        public IFormFile ServiceDoc { get; set; }
    }
}
