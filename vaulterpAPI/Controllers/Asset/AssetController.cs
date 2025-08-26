using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.VisualBasic;
using Npgsql;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using vaulterpAPI.Models.Asset;
using static System.Net.Mime.MediaTypeNames;

namespace vaulterpAPI.Controllers.Asset
{
    [ApiController]
    [Route("api/asset/[controller]")]
    public class AssetController : ControllerBase
    {
        private readonly IConfiguration _configuration;
        public AssetController(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        private string GetConnectionString() =>
            _configuration.GetConnectionString("DefaultConnection");

        [HttpGet]
        public async Task<IActionResult> GetAllAssets(int officeId)
        {
            var assets = new List<AssetDto>();
            using var conn = new NpgsqlConnection(GetConnectionString());
            using var cmd = new NpgsqlCommand(@"SELECT asset_id, asset_code, asset_name, asset_type_id, office_id, 
                   model_number, serial_number, purchase_date, warranty_expiry,
                   last_service_date, next_service_date,
                   manufacturer, supplier, is_active, created_on, created_by
            FROM asset.asset_master
            WHERE office_id = @office_id AND is_active = true", conn);
            cmd.Parameters.AddWithValue("@office_id", officeId);
            await conn.OpenAsync();
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                assets.Add(new AssetDto
                {
                    AssetId = reader.GetInt32(0),
                    AssetCode = reader.GetString(1),
                    AssetName = reader.GetString(2),
                    AssetTypeId = reader.GetInt32(3),
                    OfficeId = reader.GetInt32(4),
                    ModelNumber = reader.IsDBNull(5) ? null : reader.GetString(5),
                    SerialNumber = reader.IsDBNull(6) ? null : reader.GetString(6),
                    PurchaseDate = reader.IsDBNull(7) ? null : reader.GetDateTime(7),
                    WarrantyExpiry = reader.IsDBNull(8) ? null : reader.GetDateTime(8),
                    LastServiceDate = reader.IsDBNull(9) ? null : reader.GetDateTime(9),
                    NextServiceDate = reader.IsDBNull(10) ? null : reader.GetDateTime(10),
                    Manufacturer = reader.IsDBNull(11) ? null : reader.GetString(11),
                    Supplier = reader.IsDBNull(12) ? null : reader.GetString(12),
                    IsActive = reader.GetBoolean(13),
                    CreatedOn = reader.IsDBNull(14) ? null : reader.GetDateTime(14),
                    CreatedBy = reader.IsDBNull(15) ? null : reader.GetString(15)
                });
            }
            return Ok(assets);
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetAssetById(int id)
        {
            using var conn = new NpgsqlConnection(GetConnectionString());
            using var cmd = new NpgsqlCommand(@"SELECT asset_id, asset_code, asset_name, asset_type_id, office_id, 
                                                       model_number, serial_number, purchase_date, warranty_expiry,last_service_date, next_service_date,
                                                       manufacturer, supplier, is_active, created_on, created_by
                                                FROM asset.asset_master
                                                WHERE asset_id = @id", conn);
            cmd.Parameters.AddWithValue("@id", id);
            await conn.OpenAsync();
            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                var asset = new AssetDto
                {
                    AssetId = reader.GetInt32(0),
                    AssetCode = reader.GetString(1),
                    AssetName = reader.GetString(2),
                    AssetTypeId = reader.GetInt32(3),
                    OfficeId = reader.GetInt32(4),
                    ModelNumber = reader.IsDBNull(5) ? null : reader.GetString(5),
                    SerialNumber = reader.IsDBNull(6) ? null : reader.GetString(6),
                    PurchaseDate = reader.IsDBNull(7) ? null : reader.GetDateTime(7),
                    WarrantyExpiry = reader.IsDBNull(8) ? null : reader.GetDateTime(8),
                    LastServiceDate = reader.IsDBNull(9) ? null : reader.GetDateTime(9),
                    NextServiceDate = reader.IsDBNull(10) ? null : reader.GetDateTime(10),
                    Manufacturer = reader.IsDBNull(11) ? null : reader.GetString(11),
                    Supplier = reader.IsDBNull(12) ? null : reader.GetString(12),
                    IsActive = reader.GetBoolean(13),
                    CreatedOn = reader.IsDBNull(14) ? null : reader.GetDateTime(14),
                    CreatedBy = reader.IsDBNull(15) ? null : reader.GetString(15)
                };
                return Ok(asset);
            }
            return NotFound();
        }

        [HttpPost]
        public async Task<IActionResult> CreateAsset([FromBody] AssetDto dto)
        {
            using var conn = new NpgsqlConnection(GetConnectionString());
            var query = @"INSERT INTO asset.asset_master (
                            asset_code, asset_name, asset_type_id, office_id,
                            model_number, serial_number, purchase_date, warranty_expiry, last_service_date, next_service_date,
                            manufacturer, supplier, is_active, created_on, created_by)
                          VALUES (
                            @asset_code, @asset_name, @asset_type_id, @office_id,
                            @model_number, @serial_number, @purchase_date, @warranty_expiry, @last_service_date, @next_service_date,
                            @manufacturer, @supplier, true, CURRENT_TIMESTAMP, @created_by)
                          RETURNING asset_id;";
            using var cmd = new NpgsqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@asset_code", dto.AssetCode);
            cmd.Parameters.AddWithValue("@asset_name", dto.AssetName);
            cmd.Parameters.AddWithValue("@asset_type_id", dto.AssetTypeId);
            cmd.Parameters.AddWithValue("@office_id", dto.OfficeId);
            cmd.Parameters.AddWithValue("@model_number", (object?)dto.ModelNumber ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@serial_number", (object?)dto.SerialNumber ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@purchase_date", (object?)dto.PurchaseDate ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@warranty_expiry", (object?)dto.WarrantyExpiry ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@last_service_date", (object?)dto.LastServiceDate ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@next_service_date", (object?)dto.NextServiceDate ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@manufacturer", (object?)dto.Manufacturer ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@supplier", (object?)dto.Supplier ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@created_by", (object?)dto.CreatedBy ?? DBNull.Value);
            await conn.OpenAsync();
            var newId = Convert.ToInt32(await cmd.ExecuteScalarAsync());
            return Ok(new { message = "Asset created successfully", id = newId });
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateAsset(int id, [FromBody] AssetDto dto)
        {
            using var conn = new NpgsqlConnection(GetConnectionString());
            var query = @"UPDATE asset.asset_master
                          SET asset_code = @asset_code,
                              asset_name = @asset_name,
                              asset_type_id = @asset_type_id,
                              office_id = @office_id,
                              model_number = @model_number,
                              serial_number = @serial_number,
                              purchase_date = @purchase_date,
                              warranty_expiry = @warranty_expiry,
                                last_service_date = @last_service_date,
                                next_service_date = @next_service_date,
                              manufacturer = @manufacturer,
                              supplier = @supplier,
                              is_active = @is_active,
                              created_by = @created_by
                          WHERE asset_id = @id";
            using var cmd = new NpgsqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@id", id);
            cmd.Parameters.AddWithValue("@asset_code", dto.AssetCode);
            cmd.Parameters.AddWithValue("@asset_name", dto.AssetName);
            cmd.Parameters.AddWithValue("@asset_type_id", dto.AssetTypeId);
            cmd.Parameters.AddWithValue("@office_id", dto.OfficeId);
            cmd.Parameters.AddWithValue("@model_number", (object?)dto.ModelNumber ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@serial_number", (object?)dto.SerialNumber ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@purchase_date", (object?)dto.PurchaseDate ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@warranty_expiry", (object?)dto.WarrantyExpiry ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@last_service_date", (object?)dto.LastServiceDate ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@next_service_date", (object?)dto.NextServiceDate ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@manufacturer", (object?)dto.Manufacturer ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@supplier", (object?)dto.Supplier ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@is_active", dto.IsActive);
            cmd.Parameters.AddWithValue("@created_by", (object?)dto.CreatedBy ?? DBNull.Value);
            await conn.OpenAsync();
            var rows = await cmd.ExecuteNonQueryAsync();
            return rows > 0 ? Ok("Asset updated successfully") : NotFound();
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteAsset(int id)
        {
            using var conn = new NpgsqlConnection(GetConnectionString());
            var query = @"UPDATE asset.asset_master SET is_active = false WHERE asset_id = @id";
            using var cmd = new NpgsqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@id", id);
            await conn.OpenAsync();
            var rows = await cmd.ExecuteNonQueryAsync();
            return rows > 0 ? Ok("Asset deactivated successfully") : NotFound();
        }

        [HttpGet("GetAssets")]
        public async Task<IActionResult> GetAssets(int officeId)
        {
            var assets = new List<AssetDto>();

            try
            {
                using var conn = new NpgsqlConnection(GetConnectionString());
                using var cmd = new NpgsqlCommand(@"
            SELECT asset_id, asset_code, asset_name, asset_type_id, office_id, 
                   model_number, serial_number, purchase_date, warranty_expiry,
                   last_service_date, next_service_date,
                   manufacturer, supplier, is_active, created_on, created_by
            FROM asset.asset_master
            WHERE office_id = @office_id AND is_active = true", conn);

                cmd.Parameters.AddWithValue("@office_id", officeId);

                await conn.OpenAsync();
                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    assets.Add(new AssetDto
                    {
                        AssetId = reader.GetInt32(reader.GetOrdinal("asset_id")),
                        AssetCode = reader.GetString(reader.GetOrdinal("asset_code")),
                        AssetName = reader.GetString(reader.GetOrdinal("asset_name")),
                        AssetTypeId = reader.GetInt32(reader.GetOrdinal("asset_type_id")),
                        OfficeId = reader.GetInt32(reader.GetOrdinal("office_id")),
                        ModelNumber = reader.IsDBNull(reader.GetOrdinal("model_number")) ? null : reader.GetString(reader.GetOrdinal("model_number")),
                        SerialNumber = reader.IsDBNull(reader.GetOrdinal("serial_number")) ? null : reader.GetString(reader.GetOrdinal("serial_number")),
                        PurchaseDate = reader.IsDBNull(reader.GetOrdinal("purchase_date")) ? null : reader.GetDateTime(reader.GetOrdinal("purchase_date")),
                        WarrantyExpiry = reader.IsDBNull(reader.GetOrdinal("warranty_expiry")) ? null : reader.GetDateTime(reader.GetOrdinal("warranty_expiry")),

                        LastServiceDate = reader.IsDBNull(reader.GetOrdinal("last_service_date")) ? null : reader.GetDateTime(reader.GetOrdinal("last_service_date")),
                        NextServiceDate = reader.IsDBNull(reader.GetOrdinal("next_service_date")) ? null : reader.GetDateTime(reader.GetOrdinal("next_service_date")),

                        Manufacturer = reader.IsDBNull(reader.GetOrdinal("manufacturer")) ? null : reader.GetString(reader.GetOrdinal("manufacturer")),
                        Supplier = reader.IsDBNull(reader.GetOrdinal("supplier")) ? null : reader.GetString(reader.GetOrdinal("supplier")),
                        IsActive = reader.GetBoolean(reader.GetOrdinal("is_active")),
                        CreatedOn = reader.IsDBNull(reader.GetOrdinal("created_on")) ? null : reader.GetDateTime(reader.GetOrdinal("created_on")),
                        CreatedBy = reader.IsDBNull(reader.GetOrdinal("created_by")) ? null : reader.GetString(reader.GetOrdinal("created_by"))
                    });
                }

                var passedServiceDates = assets
                    .Where(a => a.NextServiceDate.HasValue && a.NextServiceDate.Value < DateTime.Now)
                    .ToList();

                var upcomingServiceDates = assets
                    .Where(a => !a.NextServiceDate.HasValue || a.NextServiceDate.Value >= DateTime.Now)
                    .ToList();

                var response = new
                {
                    PassedServiceDates = passedServiceDates,
                    UpcomingServiceDates = upcomingServiceDates
                };

                return Ok(response);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Message = "Error retrieving assets", Error = ex.Message });
            }
        }

        [HttpGet("GetAssetCheckOutData")]
        public async Task<IActionResult> GetAssetCheckOutData(int officeId)
        {
            var list = new List<AssetTransaction>();

            var sql = @"
    SELECT 
        am.asset_id AS Id,
        am.asset_name AS Name,
        at.return_date AS ReturnDate,
        at.checkout_datetime AS CheckOutDateTime,
        at.tentative_return_date AS TentativeReturnDate,
        at.purpose,
        at.approved_by,
        at.returned_by
    FROM asset.asset_master am
    LEFT JOIN (
        SELECT DISTINCT ON (asset_id) 
            asset_id,
            return_date,
            checkout_datetime,
            tentative_return_date,
            purpose,
            approved_by,
            returned_by
        FROM asset.asset_checkout
        ORDER BY asset_id, id DESC
    ) at ON am.asset_id = at.asset_id
    WHERE (am.is_active = true OR am.is_active IS NULL)
      AND am.office_id = @office_id
    ORDER BY am.asset_name;";

            try
            {
                using var conn = new Npgsql.NpgsqlConnection(GetConnectionString());
                using var cmd = new Npgsql.NpgsqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@office_id", officeId);

                await conn.OpenAsync();
                using var reader = await cmd.ExecuteReaderAsync();

                while (await reader.ReadAsync())
                {
                    list.Add(new AssetTransaction
                    {
                        Id = reader.GetInt32(reader.GetOrdinal("Id")),
                        Name = reader.GetString(reader.GetOrdinal("Name")),
                        ReturnDateNullable = reader.IsDBNull(reader.GetOrdinal("ReturnDate")) ? (DateTime?)null : reader.GetDateTime(reader.GetOrdinal("ReturnDate")),
                        CheckOutDateTime = reader.IsDBNull(reader.GetOrdinal("CheckOutDateTime")) ? null : reader.GetDateTime(reader.GetOrdinal("CheckOutDateTime")),
                        TentativeReturnDate = reader.IsDBNull(reader.GetOrdinal("TentativeReturnDate")) ? null : reader.GetDateTime(reader.GetOrdinal("TentativeReturnDate")),
                        Purpose = reader.IsDBNull(reader.GetOrdinal("purpose")) ? null : reader.GetString(reader.GetOrdinal("purpose")),
                        ApprovedBy = reader.IsDBNull(reader.GetOrdinal("approved_by")) ? null : reader.GetString(reader.GetOrdinal("approved_by")),
                        ReturnedBy = reader.IsDBNull(reader.GetOrdinal("returned_by")) ? null : reader.GetString(reader.GetOrdinal("returned_by"))
                    });
                }
                return Ok(list);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Message = "Error fetching asset checkout data", Error = ex.Message });
            }
        }

        [HttpPost("ManageCheckOut")]
        public IActionResult ManageCheckOut([FromBody] CheckOutModel model)
        {
            try
            {
                using (var connection = new NpgsqlConnection(GetConnectionString()))
                {
                    connection.Open();

                    bool hasSpareFields = model.SpareFields != null
                                          && model.SpareFields.Count > 0
                                          && !string.IsNullOrWhiteSpace(model.SpareFields[0].SpareName);

                    string insertSql = @"
            INSERT INTO asset.asset_checkout
            (asset_id, asset_name, spare_name, assignee_name, purpose, checkout_datetime, out_from, sent_to, tentative_return_date, image_out, approved_by, spare_amount)
            VALUES (@asset_id, @asset_name, @spare_name, @assignee_name, @purpose, @checkout_datetime, @out_from, @sent_to, @tentative_return_date, @image_out, @approved_by, @spare_amount)";

                    if (hasSpareFields)
                    {
                        foreach (var spareField in model.SpareFields)
                        {
                            using (var cmd = new NpgsqlCommand(insertSql, connection))
                            {
                                cmd.Parameters.AddWithValue("@asset_id", model.AssetId);
                                cmd.Parameters.AddWithValue("@asset_name", model.AssetName);
                                cmd.Parameters.AddWithValue("@spare_name", (object)spareField.SpareName ?? DBNull.Value);
                                cmd.Parameters.AddWithValue("@assignee_name", (object)model.AssigneeName ?? DBNull.Value);
                                cmd.Parameters.AddWithValue("@purpose", (object)model.Purpose ?? DBNull.Value);
                                cmd.Parameters.AddWithValue("@checkout_datetime", (object)model.CheckOutDateTime ?? DBNull.Value);
                                cmd.Parameters.AddWithValue("@out_from", (object)model.OutFrom ?? DBNull.Value);
                                cmd.Parameters.AddWithValue("@sent_to", (object)model.SentTo ?? DBNull.Value);
                                cmd.Parameters.AddWithValue("@tentative_return_date", (object)spareField.TentativeReturnDate ?? DBNull.Value);
                                cmd.Parameters.AddWithValue("@approved_by", (object)model.ApprovedBy ?? DBNull.Value);
                                cmd.Parameters.AddWithValue("@spare_amount", (object)spareField.SpareAmount ?? DBNull.Value);
                                cmd.Parameters.AddWithValue("@image_out", !string.IsNullOrEmpty(model.ImageOut)
                                    ? Convert.FromBase64String(model.ImageOut)
                                    : (object)DBNull.Value);

                                cmd.ExecuteNonQuery();
                            }
                        }
                    }
                    else
                    {
                        using (var cmd = new NpgsqlCommand(insertSql, connection))
                        {
                            cmd.Parameters.AddWithValue("@asset_id", model.AssetId);
                            cmd.Parameters.AddWithValue("@asset_name", model.AssetName);
                            cmd.Parameters.AddWithValue("@spare_name", DBNull.Value);
                            cmd.Parameters.AddWithValue("@assignee_name", (object)model.AssigneeName ?? DBNull.Value);
                            cmd.Parameters.AddWithValue("@purpose", (object)model.Purpose ?? DBNull.Value);
                            cmd.Parameters.AddWithValue("@checkout_datetime", (object)model.CheckOutDateTime ?? DBNull.Value);
                            cmd.Parameters.AddWithValue("@out_from", (object)model.OutFrom ?? DBNull.Value);
                            cmd.Parameters.AddWithValue("@sent_to", (object)model.SentTo ?? DBNull.Value);
                            cmd.Parameters.AddWithValue("@tentative_return_date", (object)model.TentativeReturnDate ?? DBNull.Value);
                            cmd.Parameters.AddWithValue("@approved_by", (object)model.ApprovedBy ?? DBNull.Value);
                            cmd.Parameters.AddWithValue("@spare_amount", DBNull.Value);
                            cmd.Parameters.AddWithValue("@image_out", !string.IsNullOrEmpty(model.ImageOut)
                                ? Convert.FromBase64String(model.ImageOut)
                                : (object)DBNull.Value);

                            cmd.ExecuteNonQuery();
                        }
                    }
                }

                return Ok("Record inserted successfully into asset_check_out.");
            }
            catch (Exception ex)
            {
                return StatusCode(500, "Error occurred: " + ex.Message);
            }
        }

        [HttpPut("ManageCheckIn")]
        public IActionResult ManageCheckIn([FromBody] CheckInModel model)
        {
            try
            {
                using (var connection = new NpgsqlConnection(GetConnectionString()))
                {
                    connection.Open();

                    bool hasSpareFields = model.SpareFields != null
                                          && model.SpareFields.Count > 0
                                          && !string.IsNullOrWhiteSpace(model.SpareFields[0].SpareName);

                    string updateSql = @"
UPDATE asset.asset_checkout
SET returned_by = @returned_by,
    return_date = @return_date,
    image_in = @image_in,
    return_condition = @return_condition,
    spare_amount = @spare_amount
WHERE id = (
    SELECT id
    FROM asset.asset_checkout
    WHERE asset_id = @asset_id
      AND (spare_name = @spare_name OR (spare_name IS NULL AND @spare_name IS NULL))
      AND return_date IS NULL
    ORDER BY id DESC
    LIMIT 1
)";

                    if (hasSpareFields)
                    {
                        foreach (var spare in model.SpareFields)
                        {
                            using (var cmd = new NpgsqlCommand(updateSql, connection))
                            {
                                cmd.Parameters.AddWithValue("@returned_by", (object)model.ReturnedBy ?? DBNull.Value);
                                cmd.Parameters.AddWithValue("@return_date", (object)(model.ReturnDateTime ?? DateTime.Now));
                                cmd.Parameters.AddWithValue("@asset_id", model.AssetId);
                                cmd.Parameters.AddWithValue("@spare_name", (object)spare.SpareName ?? DBNull.Value);
                                cmd.Parameters.AddWithValue("@return_condition", (object)model.ReturnCondition ?? DBNull.Value);
                                cmd.Parameters.AddWithValue("@spare_amount", (object)spare.SpareAmount ?? DBNull.Value);
                                cmd.Parameters.AddWithValue("@image_in",
                                    !string.IsNullOrEmpty(model.ImageIn)
                                        ? Convert.FromBase64String(model.ImageIn)
                                        : (object)DBNull.Value);

                                cmd.ExecuteNonQuery();
                            }
                        }
                    }
                    else
                    {
                        using (var cmd = new NpgsqlCommand(updateSql, connection))
                        {
                            cmd.Parameters.AddWithValue("@returned_by", (object)model.ReturnedBy ?? DBNull.Value);
                            cmd.Parameters.AddWithValue("@return_date", (object)(model.ReturnDateTime ?? DateTime.Now));
                            cmd.Parameters.AddWithValue("@asset_id", model.AssetId);
                            cmd.Parameters.AddWithValue("@spare_name", DBNull.Value);
                            cmd.Parameters.AddWithValue("@return_condition", (object)model.ReturnCondition ?? DBNull.Value);
                            cmd.Parameters.AddWithValue("@spare_amount", DBNull.Value);
                            cmd.Parameters.AddWithValue("@image_in",
                                !string.IsNullOrEmpty(model.ImageIn)
                                    ? Convert.FromBase64String(model.ImageIn)
                                    : (object)DBNull.Value);

                            cmd.ExecuteNonQuery();
                        }
                    }

                    return Ok("Record updated successfully in asset_check_out.");
                }
            }
            catch (Exception ex)
            {
                return StatusCode(500, "Error occurred: " + ex.Message);
            }
        }

        [HttpGet("GetCheckOutRecordsByAsset")]
        public async Task<IActionResult> GetCheckOutRecordsByAsset(int assetId)
        {
            var checkOutRecords = new List<AssetTransactions>();

            var sql = @"
SELECT 
    ac.id,
    ac.asset_id,
    ac.asset_name,
    ac.spare_name,
    ac.assignee_name,
    ac.purpose,
    ac.checkout_datetime,
    ac.out_from,
    ac.sent_to,
    ac.tentative_return_date,
    ac.returned_by,
    ac.return_date,
    ac.return_condition,
    ac.approved_by,
    ac.spare_amount,
    ac.image_out,
    ac.image_in
FROM asset.asset_checkout ac
WHERE ac.asset_id = @asset_id
ORDER BY ac.checkout_datetime DESC";

            try
            {
                using var conn = new NpgsqlConnection(GetConnectionString());
                using var cmd = new NpgsqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@asset_id", assetId);

                await conn.OpenAsync();

                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    checkOutRecords.Add(new AssetTransactions
                    {
                        Id = reader.GetInt32(reader.GetOrdinal("id")),
                        AssetId = reader.GetInt32(reader.GetOrdinal("asset_id")),
                        Name = reader.GetString(reader.GetOrdinal("asset_name")),
                        SpareName = reader.IsDBNull(reader.GetOrdinal("spare_name")) ? null : reader.GetString(reader.GetOrdinal("spare_name")),
                        AssigneeName = reader.IsDBNull(reader.GetOrdinal("assignee_name")) ? null : reader.GetString(reader.GetOrdinal("assignee_name")),
                        Purpose = reader.IsDBNull(reader.GetOrdinal("purpose")) ? null : reader.GetString(reader.GetOrdinal("purpose")),
                        CheckOutDateTime = reader.IsDBNull(reader.GetOrdinal("checkout_datetime")) ? null : reader.GetDateTime(reader.GetOrdinal("checkout_datetime")),
                        OutFrom = reader.IsDBNull(reader.GetOrdinal("out_from")) ? null : reader.GetString(reader.GetOrdinal("out_from")),
                        SentTo = reader.IsDBNull(reader.GetOrdinal("sent_to")) ? null : reader.GetString(reader.GetOrdinal("sent_to")),
                        TentativeReturnDate = reader.IsDBNull(reader.GetOrdinal("tentative_return_date")) ? null : reader.GetDateTime(reader.GetOrdinal("tentative_return_date")),
                        ReturnedBy = reader.IsDBNull(reader.GetOrdinal("returned_by")) ? null : reader.GetString(reader.GetOrdinal("returned_by")),
                        ReturnDateNullable = reader.IsDBNull(reader.GetOrdinal("return_date")) ? null : reader.GetDateTime(reader.GetOrdinal("return_date")),
                        ReturnCondition = reader.IsDBNull(reader.GetOrdinal("return_condition")) ? null : reader.GetString(reader.GetOrdinal("return_condition")),
                        ApprovedBy = reader.IsDBNull(reader.GetOrdinal("approved_by")) ? null : reader.GetString(reader.GetOrdinal("approved_by")),
                        SpareAmount = reader.IsDBNull(reader.GetOrdinal("spare_amount")) ? (decimal?)null : reader.GetDecimal(reader.GetOrdinal("spare_amount")),
                        ImageOut = reader.IsDBNull(reader.GetOrdinal("image_out")) ? null : (byte[])reader["image_out"],
                        ImageIn = reader.IsDBNull(reader.GetOrdinal("image_in")) ? null : (byte[])reader["image_in"]
                    });
                }

                return Ok(checkOutRecords);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Message = "Error retrieving checkout records", Error = ex.Message });
            }
        }
    }
}
