namespace vaulterpAPI.Models.Asset
{
    public class AssetDto
    {
        public int AssetId { get; set; }
        public string AssetCode { get; set; }
        public string AssetName { get; set; }
        public int AssetTypeId { get; set; }
        public int OfficeId { get; set; }
        public string? ModelNumber { get; set; }
        public string? SerialNumber { get; set; }
        public DateTime? PurchaseDate { get; set; }
        public DateTime? WarrantyExpiry { get; set; }

        public DateTime? NextServiceDate { get; set; }

        public DateTime? LastServiceDate { get; set; }

        public string? Manufacturer { get; set; }
        public string? Supplier { get; set; }
        public bool IsActive { get; set; }
        public DateTime? CreatedOn { get; set; }
        public string? CreatedBy { get; set; }
    }

    public class AssetOperationMappingRequest
    {
        public int AssetId { get; set; }
        public List<int> OperationIds { get; set; } = new();
        public int UpdatedBy { get; set; }
    }

    public class AssetCheckInOut
    {
        public int Id { get; set; }
        public int? AssetId { get; set; }
        public string AssetName { get; set; }
        public string SpareName { get; set; }
        public string CheckoutTo { get; set; }
        public string AssigneeName { get; set; }
        public string Purpose { get; set; }
        public DateTime? CheckOutDateTime { get; set; }
        public string OutFrom { get; set; }
        public string SentTo { get; set; }
        public DateTime? TentativeReturnDate { get; set; }
        public byte[] ImageOut { get; set; }
        public string ReturnedBy { get; set; }
        public DateTime? ReturnDate { get; set; }
        public string ReturnCondition { get; set; }
        public byte[] ImageIn { get; set; }
        public string ApprovedBy { get; set; }

        // ✅ Added spare amount
        public int? SpareAmount { get; set; }

        public int? OfficeId { get; set; }
        public string CreatedBy { get; set; }
        public DateTime CreatedOn { get; set; }
        public string UpdatedBy { get; set; }
        public DateTime? UpdatedOn { get; set; }
    }

    public class AssetTransaction
    {
        public int Id { get; set; }
        public string Name { get; set; }

        // Nullable property for DB mapping
        public DateTime? ReturnDateNullable { get; set; }

        // Non-nullable property for usage, returns default date if null
        public DateTime ReturnDate => ReturnDateNullable ?? new DateTime(1900, 1, 1);

        public DateTime? CheckOutDateTime { get; set; }
        public DateTime? TentativeReturnDate { get; set; }
        public string Purpose { get; set; }
        public string ApprovedBy { get; set; }
        public string ReturnedBy { get; set; }
    }

    public class AssetTransactions
    {
        public int Id { get; set; }                    // Primary key of checkout record
        public int AssetId { get; set; }               // FK to asset_master
        public string Name { get; set; }               // Asset name
        public string? SpareName { get; set; }         // Optional spare part name
        public string? AssigneeName { get; set; }      // Person assigned
        public string? Purpose { get; set; }           // Purpose of checkout
        public DateTime? CheckOutDateTime { get; set; }// When asset was checked out
        public string? OutFrom { get; set; }           // From which location
        public string? SentTo { get; set; }            // To whom/location
        public DateTime? TentativeReturnDate { get; set; }// Expected return date
        public string? ReturnedBy { get; set; }        // Who returned
        public DateTime? ReturnDateNullable { get; set; }// Actual return date
        public string? ReturnCondition { get; set; }   // Condition on return
        public string? ApprovedBy { get; set; }        // Approver
        public decimal? SpareAmount { get; set; }      // Cost of spare if any
        public byte[]? ImageOut { get; set; }          // Image while checking out (binary)
        public byte[]? ImageIn { get; set; }           // Image while checking in (binary)
    }

    public class CheckOutModel
    {
        public int AssetId { get; set; }
        public string AssetName { get; set; }
        public string AssigneeName { get; set; }
        public string Purpose { get; set; }
        public DateTime? CheckOutDateTime { get; set; }
        public string OutFrom { get; set; }
        public string SentTo { get; set; }
        public DateTime? TentativeReturnDate { get; set; }
        public string ImageOut { get; set; } // Base64 string
        public string ApprovedBy { get; set; }

        public List<SpareFieldModel> SpareFields { get; set; }
    }

    public class SpareFieldModel
    {
        public string SpareName { get; set; }
        public DateTime? TentativeReturnDate { get; set; }

        // ✅ Spare quantity
        public int? SpareAmount { get; set; }

        // ✅ Added for Check-In
        public DateTime? ReturnDateTime { get; set; }
    }

    public class CheckInModel
    {
        public int AssetId { get; set; }
        public string AssetName { get; set; }
        public DateTime? CheckOutDateTime { get; set; }
        public DateTime? TentativeReturnDate { get; set; }
        public string ReturnedBy { get; set; }
        public DateTime? ReturnDateTime { get; set; }
        public string ImageIn { get; set; }

        // ✅ Added return condition
        public string ReturnCondition { get; set; }

        public List<SpareField> SpareFields { get; set; }
    }

    public class SpareField
    {
        public string SpareName { get; set; }
        public DateTime? TentativeReturnDate { get; set; }
        public DateTime? ReturnDateTime { get; set; }

        // ✅ Spare quantity (for check-in too)
        public int? SpareAmount { get; set; }
    }



}
