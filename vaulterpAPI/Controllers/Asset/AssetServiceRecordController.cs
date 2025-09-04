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

        [HttpGet("GetServiceDueSummary")]
        public async Task<IActionResult> GetServiceDueSummary(
     string filterType,
     DateTime? fromDate = null,
     DateTime? toDate = null,
     int? month = null,
     int? year = null)
        {
            try
            {
                using var conn = new NpgsqlConnection(GetConnectionString());
                await conn.OpenAsync();

                string dateCondition = filterType.ToLower() switch
                {
                    "date" or "week" when fromDate != null && toDate != null =>
                        $"next_service_date BETWEEN @fromDate AND @toDate",

                    "month" when month != null && year != null =>
                        $"DATE_PART('month', next_service_date) = @month AND DATE_PART('year', next_service_date) = @year",

                    "year" when year != null =>
                        $"DATE_PART('year', next_service_date) = @year",

                    _ => throw new ArgumentException("Invalid filter type or missing parameters")
                };

                string query = $@"
            SELECT asset_id, asset_name, last_service_date, next_service_date
            FROM asset.asset_master
            WHERE 
                next_service_date IS NOT NULL
                AND (
                    next_service_date < CURRENT_DATE -- Overdue
                    OR ({dateCondition})             -- Upcoming in selected period
                )
            ORDER BY next_service_date ASC;";

                using var cmd = new NpgsqlCommand(query, conn);

                // parameters
                if (fromDate != null) cmd.Parameters.AddWithValue("@fromDate", fromDate.Value.Date);
                if (toDate != null) cmd.Parameters.AddWithValue("@toDate", toDate.Value.Date);
                if (month != null) cmd.Parameters.AddWithValue("@month", month.Value);
                if (year != null) cmd.Parameters.AddWithValue("@year", year.Value);

                using var reader = await cmd.ExecuteReaderAsync();

                var results = new List<dynamic>();
                int overdueCount = 0;
                int upcomingCount = 0;

                while (await reader.ReadAsync())
                {
                    DateTime? nextServiceDate = reader.IsDBNull(reader.GetOrdinal("next_service_date"))
                        ? (DateTime?)null
                        : reader.GetDateTime(reader.GetOrdinal("next_service_date"));

                    string status = "Unknown";
                    if (nextServiceDate.HasValue)
                    {
                        if (nextServiceDate.Value < DateTime.Today)
                        {
                            status = "Overdue";
                            overdueCount++;
                        }
                        else
                        {
                            status = "Upcoming";
                            upcomingCount++;
                        }
                    }

                    results.Add(new
                    {
                        AssetId = reader.GetInt32(reader.GetOrdinal("asset_id")),
                        AssetName = reader.IsDBNull(reader.GetOrdinal("asset_name")) ? null : reader.GetString(reader.GetOrdinal("asset_name")),
                        LastServiceDate = reader.IsDBNull(reader.GetOrdinal("last_service_date")) ? null :
                                          reader.GetDateTime(reader.GetOrdinal("last_service_date")).ToString("yyyy-MM-dd"),
                        NextServiceDate = nextServiceDate?.ToString("yyyy-MM-dd"),
                        Status = status
                    });
                }

                var response = new
                {
                    Summary = new
                    {
                        Overdue = overdueCount,
                        Upcoming = upcomingCount,
                        Total = overdueCount + upcomingCount
                    },
                    Data = results
                };

                return Ok(response);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Message = "Error retrieving service summary", Error = ex.Message });
            }
        }

    }
}
