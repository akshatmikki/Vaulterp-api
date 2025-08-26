using Microsoft.AspNetCore.Mvc;
using Npgsql;
using vaulterpAPI.Models.Asset;

namespace vaulterpAPI.Controllers.AssetServiceRecord
{
    [ApiController]
    [Route("api/assetservice/[controller]")]
    public class AssetServiceRecordController : ControllerBase
    {
        private readonly IConfiguration _configuration;
        public AssetServiceRecordController(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        private string GetConnectionString() =>
            _configuration.GetConnectionString("DefaultConnection");

        [HttpGet("GetServiceHistory")]
        public async Task<IActionResult> GetServiceHistory(int assetId)
        {
            try
            {
                using var conn = new NpgsqlConnection(GetConnectionString());
                using var cmd = new NpgsqlCommand(@"
                    SELECT id, assetid, servicedate, nextservicedate, image, remark,
                           servicedoc, servicecost, servicedby, approvedby
                    FROM asset.asset_service_records
                    WHERE assetid = @assetid
                    ORDER BY servicedate DESC;", conn);

                cmd.Parameters.AddWithValue("@assetid", assetId);

                await conn.OpenAsync();
                using var reader = await cmd.ExecuteReaderAsync();

                var serviceRecords = new List<AssetServiceRecordDto>();

                while (await reader.ReadAsync())
                {
                    serviceRecords.Add(new AssetServiceRecordDto
                    {
                        Id = reader.GetInt32(reader.GetOrdinal("id")),
                        AssetId = reader.IsDBNull(reader.GetOrdinal("assetid")) ? 0 : reader.GetInt32(reader.GetOrdinal("assetid")),
                        ServiceDate = reader.IsDBNull(reader.GetOrdinal("servicedate")) ? null :
                                      reader.GetDateTime(reader.GetOrdinal("servicedate")).ToString("yyyy-MM-dd"),
                        NextServiceDate = reader.IsDBNull(reader.GetOrdinal("nextservicedate")) ? null :
                                          reader.GetDateTime(reader.GetOrdinal("nextservicedate")).ToString("yyyy-MM-dd"),
                        Image = reader.IsDBNull(reader.GetOrdinal("image")) ? null :
                                Convert.ToBase64String((byte[])reader["image"]),
                        Remark = reader.IsDBNull(reader.GetOrdinal("remark")) ? null : reader.GetString(reader.GetOrdinal("remark")),
                        ServiceDoc = reader.IsDBNull(reader.GetOrdinal("servicedoc")) ? null :
                                     Convert.ToBase64String((byte[])reader["servicedoc"]),
                        ServiceCost = reader.IsDBNull(reader.GetOrdinal("servicecost")) ? 0 : reader.GetInt32(reader.GetOrdinal("servicecost")),
                        ServicedBy = reader.IsDBNull(reader.GetOrdinal("servicedby")) ? null : reader.GetString(reader.GetOrdinal("servicedby")),
                        ApprovedBy = reader.IsDBNull(reader.GetOrdinal("approvedby")) ? null : reader.GetString(reader.GetOrdinal("approvedby"))
                    });
                }

                return Ok(serviceRecords);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Message = "Error retrieving service history", Error = ex.Message });
            }
        }

        [HttpPost("SaveServiceRecord")]
        public async Task<IActionResult> SaveServiceRecord([FromForm] AssetServiceRecordForm record)
        {
            if (record.AssetId <= 0 || record.ServiceDate == null || record.NextServiceDate == null)
            {
                return BadRequest("Invalid input data.");
            }

            try
            {
                using var conn = new NpgsqlConnection(GetConnectionString());
                await conn.OpenAsync();

                using var cmd = new NpgsqlCommand(@"
            INSERT INTO asset.asset_service_records
                (assetid, servicedate, nextservicedate, image, remark,
                 servicedoc, servicecost, servicedby, approvedby,
                 createdby, createdon)
            VALUES
                (@assetid, @servicedate, @nextservicedate, @image, @remark,
                 @servicedoc, @servicecost, @servicedby, @approvedby,
                 @createdby, CURRENT_TIMESTAMP);

            UPDATE asset.asset_master
            SET last_service_date = @servicedate,
                next_service_date = @nextservicedate
            WHERE asset_id = @assetid;", conn);

                cmd.Parameters.AddWithValue("@assetid", record.AssetId);
                cmd.Parameters.AddWithValue("@servicedate", record.ServiceDate.Value);
                cmd.Parameters.AddWithValue("@nextservicedate", record.NextServiceDate.Value);

                // Convert image to byte[] if provided
                if (record.Image != null)
                {
                    using var ms = new MemoryStream();
                    await record.Image.CopyToAsync(ms);
                    cmd.Parameters.AddWithValue("@image", ms.ToArray());
                }
                else
                {
                    cmd.Parameters.AddWithValue("@image", DBNull.Value);
                }

                // Convert service doc to byte[] if provided
                if (record.ServiceDoc != null)
                {
                    using var ms = new MemoryStream();
                    await record.ServiceDoc.CopyToAsync(ms);
                    cmd.Parameters.AddWithValue("@servicedoc", ms.ToArray());
                }
                else
                {
                    cmd.Parameters.AddWithValue("@servicedoc", DBNull.Value);
                }

                cmd.Parameters.AddWithValue("@remark", string.IsNullOrWhiteSpace(record.Remark) ? DBNull.Value : record.Remark);
                cmd.Parameters.AddWithValue("@servicecost", record.ServiceCost);
                cmd.Parameters.AddWithValue("@servicedby", string.IsNullOrWhiteSpace(record.ServicedBy) ? DBNull.Value : record.ServicedBy);
                cmd.Parameters.AddWithValue("@approvedby", string.IsNullOrWhiteSpace(record.ApprovedBy) ? DBNull.Value : record.ApprovedBy);

                cmd.Parameters.AddWithValue("@createdby", string.IsNullOrWhiteSpace(record.CreatedBy) ? DBNull.Value : record.CreatedBy);

                var rows = await cmd.ExecuteNonQueryAsync();
                return rows > 0 ? Ok("Service Record added successfully.") :
                                  StatusCode(500, "Failed to add Service Record.");
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Message = "Error saving service record", Error = ex.Message });
            }
        }
    }
}
