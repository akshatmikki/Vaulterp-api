using Microsoft.AspNetCore.Mvc;
using Npgsql;
using vaulterpAPI.Models.Planning;

namespace vaulterpAPI.Controllers.Planning
{
    [ApiController]
    [Route("api/planning/[controller]")]
    public class ContructionController : ControllerBase
    {
        private readonly IConfiguration _configuration;
        public ContructionController(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        private string GetConnectionString() =>
            _configuration.GetConnectionString("DefaultConnection");

        // ✅ GET by officeId
        [HttpGet]
        public async Task<IActionResult> GetAllByOffice([FromQuery] int officeId)
        {
            var list = new List<ContructionDto>();
            using var conn = new NpgsqlConnection(GetConnectionString());
            var query = "SELECT * FROM planning.contruction WHERE office_id = @office_id AND is_active = TRUE";
            using var cmd = new NpgsqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@office_id", officeId);

            await conn.OpenAsync();
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(new ContructionDto
                {
                    Id = reader.GetInt32(reader.GetOrdinal("id")),
                    InternalWoid = reader.IsDBNull(reader.GetOrdinal("internal_woid")) ? null : reader.GetInt32(reader.GetOrdinal("internal_woid")),
                    OperationId = reader.IsDBNull(reader.GetOrdinal("operation_id")) ? null : reader.GetInt32(reader.GetOrdinal("operation_id")),
                    ProductId = reader.IsDBNull(reader.GetOrdinal("product_id")) ? null : reader.GetInt32(reader.GetOrdinal("product_id")),
                    ItemId = reader.IsDBNull(reader.GetOrdinal("item_id")) ? null : reader.GetInt32(reader.GetOrdinal("item_id")),
                    Specification = reader.IsDBNull(reader.GetOrdinal("specification")) ? null : reader.GetString(reader.GetOrdinal("specification")),
                    gradecode = reader.IsDBNull(reader.GetOrdinal("grade_code")) ? null : reader.GetString(reader.GetOrdinal("grade_code")),
                    Value = reader.IsDBNull(reader.GetOrdinal("value")) ? null : reader.GetString(reader.GetOrdinal("value")),
                    OfficeId = reader.IsDBNull(reader.GetOrdinal("office_id")) ? null : reader.GetInt32(reader.GetOrdinal("office_id")),
                    IsActive = reader.IsDBNull(reader.GetOrdinal("is_active")) ? null : reader.GetBoolean(reader.GetOrdinal("is_active")),
                    CreatedOn = reader.IsDBNull(reader.GetOrdinal("created_on")) ? null : reader.GetDateTime(reader.GetOrdinal("created_on")),
                    CreatedBy = reader.IsDBNull(reader.GetOrdinal("created_by")) ? null : reader.GetInt32(reader.GetOrdinal("created_by")),
                    UpdatedBy = reader.IsDBNull(reader.GetOrdinal("updated_by")) ? null : reader.GetInt32(reader.GetOrdinal("updated_by")),
                    UpdatedOn = reader.IsDBNull(reader.GetOrdinal("updated_on")) ? null : reader.GetDateTime(reader.GetOrdinal("updated_on"))
                });
            }

            var grouped = list
                .GroupBy(x => new { x.InternalWoid, x.OperationId, x.ProductId, x.ItemId })
                .Select(g => new
                {
                    internalWoid = g.Key.InternalWoid,
                    operationId = g.Key.OperationId,
                    productId = g.Key.ProductId,
                    itemId = g.Key.ItemId,
                    gradecode = g.Select(i => i.gradecode).FirstOrDefault(),
                    items = g.Select(i => new
                    {
                        i.Id,
                        i.Specification,
                        i.Value,
                        i.CreatedOn,
                        i.CreatedBy,
                        i.UpdatedBy,
                        i.UpdatedOn
                    }).ToList()
                }).ToList();

            return Ok(grouped);
        }

        // ✅ POST (insert list)
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] List<ContructionDto> dtoList)
        {
            using var conn = new NpgsqlConnection(GetConnectionString());
            await conn.OpenAsync();
            using var tx = await conn.BeginTransactionAsync();

            try
            {
                string? gradeCode = dtoList.FirstOrDefault()?.gradecode;

                if (string.IsNullOrEmpty(gradeCode))
                {
                    // build gradeCode automatically (old logic)
                    var thicknessRow = dtoList.FirstOrDefault(x => x.Specification?.ToLower() == "min. thickness");
                    var colorRow = dtoList.FirstOrDefault(x => x.Specification?.ToLower() == "color");

                    if (thicknessRow != null && thicknessRow.Value != null && thicknessRow.ItemId != null && thicknessRow.OperationId != null)
                    {
                        {
                            // Get item name
                            string itemName = null!;
                            using (var itemCmd = new NpgsqlCommand("SELECT name FROM inventory.item WHERE id = @item_id", conn, tx))
                            {
                                itemCmd.Parameters.AddWithValue("@item_id", thicknessRow.ItemId);
                                itemName = (string?)await itemCmd.ExecuteScalarAsync() ?? "";
                            }

                            // Get operation code
                            string operationCode = null!;
                            using (var opCmd = new NpgsqlCommand("SELECT operation_code FROM master.operation_master WHERE operation_id = @operation_id", conn, tx))
                            {
                                opCmd.Parameters.AddWithValue("@operation_id", thicknessRow.OperationId);
                                operationCode = (string?)await opCmd.ExecuteScalarAsync() ?? "";
                            }

                            // Build GradeCode
                            var prefix = itemName.Length >= 3 ? itemName.Substring(0, 3).ToUpper() : itemName.ToUpper();
                            var thicknessVal = thicknessRow.Value.PadLeft(3, '0');
                            var colorVal = colorRow?.Value != null && colorRow.Value.Length >= 2 ? colorRow.Value.Substring(0, 2).ToUpper() : (colorRow?.Value?.ToUpper() ?? "");
                            gradeCode = prefix + thicknessVal + colorVal + operationCode;
                        }

                        // Insert all rows with same grade code
                        foreach (var dto in dtoList)
                        {
                            var query = @"
        INSERT INTO planning.contruction 
        (internal_woid, operation_id, product_id, item_id, specification, value, grade_code, office_id, is_active, created_by, created_on)
        VALUES
        (@internal_woid, @operation_id, @product_id, @item_id, @specification, @value, @grade_code, @office_id, TRUE, @created_by, NOW())";

                            using var cmd = new NpgsqlCommand(query, conn, tx);
                            cmd.Parameters.AddWithValue("@internal_woid", (object?)dto.InternalWoid ?? DBNull.Value);
                            cmd.Parameters.AddWithValue("@operation_id", (object?)dto.OperationId ?? DBNull.Value);
                            cmd.Parameters.AddWithValue("@product_id", (object?)dto.ProductId ?? DBNull.Value);
                            cmd.Parameters.AddWithValue("@item_id", (object?)dto.ItemId ?? DBNull.Value);
                            cmd.Parameters.AddWithValue("@specification", (object?)dto.Specification ?? DBNull.Value);
                            cmd.Parameters.AddWithValue("@value", (object?)dto.Value ?? DBNull.Value);
                            cmd.Parameters.AddWithValue("@grade_code", (object?)gradeCode ?? DBNull.Value);
                            cmd.Parameters.AddWithValue("@office_id", (object?)dto.OfficeId ?? DBNull.Value);
                            cmd.Parameters.AddWithValue("@created_by", (object?)dto.CreatedBy ?? DBNull.Value);

                            await cmd.ExecuteNonQueryAsync();
                        }

                        await tx.CommitAsync();
                    }
                }
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }

            return await GetAllByOffice(dtoList.First().OfficeId ?? 0);
        }

        // ✅ PUT (update list)
        [HttpPut("{internalWoid}")]
        public async Task<IActionResult> Update(int internalWoid, [FromBody] List<ContructionDto> dtos)
        {
            if (dtos == null || !dtos.Any())
                return BadRequest("No data provided");

            using var conn = new NpgsqlConnection(GetConnectionString());
            await conn.OpenAsync();
            using var tx = await conn.BeginTransactionAsync();

            try
            {
                foreach (var dto in dtos)
                {
                    string? gradeCode = null;

                    if (dto.Specification?.ToLower() == "min. thickness" && dto.Value != null && dto.ItemId != null && dto.OperationId != null)
                    {
                        // Item name
                        string itemName;
                        using (var itemCmd = new NpgsqlCommand("SELECT name FROM inventory.item WHERE id = @item_id", conn, tx))
                        {
                            itemCmd.Parameters.AddWithValue("@item_id", dto.ItemId);
                            itemName = (string?)await itemCmd.ExecuteScalarAsync() ?? "";
                        }

                        // Operation code
                        string operationCode;
                        using (var opCmd = new NpgsqlCommand("SELECT code FROM planning.operation WHERE id = @operation_id", conn, tx))
                        {
                            opCmd.Parameters.AddWithValue("@operation_id", dto.OperationId);
                            operationCode = (string?)await opCmd.ExecuteScalarAsync() ?? "";
                        }

                        // Min Thickness & Item prefix
                        var prefix = itemName.Length >= 3 ? itemName.Substring(0, 3).ToUpper() : itemName.ToUpper();
                        var thicknessVal = dto.Value.PadLeft(3, '0');

                        // Color
                        var colorVal = dtos.FirstOrDefault(x => x.Specification?.ToLower() == "color")?.Value;
                        if (!string.IsNullOrEmpty(colorVal) && colorVal.Length >= 2)
                            colorVal = colorVal.Substring(0, 2).ToUpper();
                        else colorVal = colorVal?.ToUpper() ?? "";

                        gradeCode = prefix + thicknessVal + colorVal + operationCode;
                    }

                    // Check if record exists
                    var checkQuery = @"
                        SELECT COUNT(*) 
                        FROM planning.contruction
                        WHERE internal_woid = @internal_woid
                          AND operation_id = @operation_id
                          AND product_id = @product_id
                          AND item_id = @item_id
                          AND specification = @specification";

                    using var checkCmd = new NpgsqlCommand(checkQuery, conn, tx);
                    checkCmd.Parameters.AddWithValue("@internal_woid", dto.InternalWoid);
                    checkCmd.Parameters.AddWithValue("@operation_id", dto.OperationId ?? (object)DBNull.Value);
                    checkCmd.Parameters.AddWithValue("@product_id", dto.ProductId ?? (object)DBNull.Value);
                    checkCmd.Parameters.AddWithValue("@item_id", dto.ItemId ?? (object)DBNull.Value);
                    checkCmd.Parameters.AddWithValue("@specification", dto.Specification ?? (object)DBNull.Value);

                    var exists = (long)await checkCmd.ExecuteScalarAsync() > 0;

                    if (dto.Value == null)
                    {
                        var deleteQuery = @"
                            DELETE FROM planning.contruction
                            WHERE internal_woid = @internal_woid
                              AND operation_id = @operation_id
                              AND product_id = @product_id
                              AND item_id = @item_id
                              AND specification = @specification";

                        using var deleteCmd = new NpgsqlCommand(deleteQuery, conn, tx);
                        deleteCmd.Parameters.AddWithValue("@internal_woid", dto.InternalWoid);
                        deleteCmd.Parameters.AddWithValue("@operation_id", dto.OperationId ?? (object)DBNull.Value);
                        deleteCmd.Parameters.AddWithValue("@product_id", dto.ProductId ?? (object)DBNull.Value);
                        deleteCmd.Parameters.AddWithValue("@item_id", dto.ItemId ?? (object)DBNull.Value);
                        deleteCmd.Parameters.AddWithValue("@specification", dto.Specification ?? (object)DBNull.Value);

                        await deleteCmd.ExecuteNonQueryAsync();
                    }
                    else if (exists)
                    {
                        var updateQuery = @"
                            UPDATE planning.contruction
                            SET value = @value,
                                grade_code = @grade_code,
                                office_id = @office_id,
                                updated_by = @updated_by,
                                updated_on = NOW()
                            WHERE internal_woid = @internal_woid
                              AND operation_id = @operation_id
                              AND product_id = @product_id
                              AND item_id = @item_id
                              AND specification = @specification";

                        using var updateCmd = new NpgsqlCommand(updateQuery, conn, tx);
                        updateCmd.Parameters.AddWithValue("@internal_woid", dto.InternalWoid);
                        updateCmd.Parameters.AddWithValue("@operation_id", dto.OperationId ?? (object)DBNull.Value);
                        updateCmd.Parameters.AddWithValue("@product_id", dto.ProductId ?? (object)DBNull.Value);
                        updateCmd.Parameters.AddWithValue("@item_id", dto.ItemId ?? (object)DBNull.Value);
                        updateCmd.Parameters.AddWithValue("@specification", dto.Specification ?? (object)DBNull.Value);
                        updateCmd.Parameters.AddWithValue("@value", dto.Value);
                        updateCmd.Parameters.AddWithValue("@grade_code", (object?)gradeCode ?? DBNull.Value);
                        updateCmd.Parameters.AddWithValue("@office_id", dto.OfficeId ?? (object)DBNull.Value);
                        updateCmd.Parameters.AddWithValue("@updated_by", dto.UpdatedBy ?? (object)DBNull.Value);

                        await updateCmd.ExecuteNonQueryAsync();
                    }
                    else
                    {
                        var insertQuery = @"
                            INSERT INTO planning.contruction
                                (internal_woid, operation_id, product_id, item_id, specification, value, grade_code, office_id, created_by, created_on, updated_by, updated_on, is_active)
                            VALUES
                                (@internal_woid, @operation_id, @product_id, @item_id, @specification, @value, @grade_code, @office_id, @created_by, NOW(), @updated_by, NOW(), TRUE)";

                        using var insertCmd = new NpgsqlCommand(insertQuery, conn, tx);
                        insertCmd.Parameters.AddWithValue("@internal_woid", dto.InternalWoid);
                        insertCmd.Parameters.AddWithValue("@operation_id", dto.OperationId ?? (object)DBNull.Value);
                        insertCmd.Parameters.AddWithValue("@product_id", dto.ProductId ?? (object)DBNull.Value);
                        insertCmd.Parameters.AddWithValue("@item_id", dto.ItemId ?? (object)DBNull.Value);
                        insertCmd.Parameters.AddWithValue("@specification", dto.Specification ?? (object)DBNull.Value);
                        insertCmd.Parameters.AddWithValue("@value", dto.Value);
                        insertCmd.Parameters.AddWithValue("@grade_code", (object?)gradeCode ?? DBNull.Value);
                        insertCmd.Parameters.AddWithValue("@office_id", dto.OfficeId ?? (object)DBNull.Value);
                        insertCmd.Parameters.AddWithValue("@created_by", dto.CreatedBy ?? (object)DBNull.Value);
                        insertCmd.Parameters.AddWithValue("@updated_by", dto.UpdatedBy ?? (object)DBNull.Value);

                        await insertCmd.ExecuteNonQueryAsync();
                    }
                }

                await tx.CommitAsync();
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }

            return Ok("Specifications updated successfully");
        }

        // ✅ DELETE by internalWoid (soft delete)
        [HttpDelete]
        public async Task<IActionResult> DeleteByInternalWoid([FromQuery] int internalWoid)
        {
            using var conn = new NpgsqlConnection(GetConnectionString());
            await conn.OpenAsync();

            var deleteQuery = @"
                UPDATE planning.contruction
                SET is_active = FALSE
                WHERE internal_woid = @internal_woid AND is_active = TRUE";

            using var deleteCmd = new NpgsqlCommand(deleteQuery, conn);
            deleteCmd.Parameters.AddWithValue("@internal_woid", internalWoid);

            var rows = await deleteCmd.ExecuteNonQueryAsync();

            if (rows == 0)
                return NotFound(new { message = $"No active rows found for internal_woid = {internalWoid}" });

            return Ok(new { message = $"{rows} rows deleted with internal_woid = {internalWoid}" });
        }

        // ✅ GET by itemId, internalWoid, operationId
        [HttpGet("by-grade")]
        public async Task<IActionResult> GetByGrade([FromQuery] int internalWoid, [FromQuery] int operationId)
        {
            var list = new List<ContructionDto>();
            using var conn = new NpgsqlConnection(GetConnectionString());

            string query = @"
        SELECT * 
        FROM planning.contruction
        WHERE internal_woid = @internal_woid
          AND operation_id = @operation_id
          AND is_active = TRUE";

            using var cmd = new NpgsqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@internal_woid", internalWoid);
            cmd.Parameters.AddWithValue("@operation_id", operationId);

            await conn.OpenAsync();
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(new ContructionDto
                {
                    Id = reader.GetInt32(reader.GetOrdinal("id")),
                    InternalWoid = reader.IsDBNull(reader.GetOrdinal("internal_woid")) ? null : reader.GetInt32(reader.GetOrdinal("internal_woid")),
                    OperationId = reader.IsDBNull(reader.GetOrdinal("operation_id")) ? null : reader.GetInt32(reader.GetOrdinal("operation_id")),
                    ProductId = reader.IsDBNull(reader.GetOrdinal("product_id")) ? null : reader.GetInt32(reader.GetOrdinal("product_id")),
                    ItemId = reader.IsDBNull(reader.GetOrdinal("item_id")) ? null : reader.GetInt32(reader.GetOrdinal("item_id")),
                    Specification = reader.IsDBNull(reader.GetOrdinal("specification")) ? null : reader.GetString(reader.GetOrdinal("specification")),
                    gradecode = reader.IsDBNull(reader.GetOrdinal("grade_code")) ? null : reader.GetString(reader.GetOrdinal("grade_code")),
                    Value = reader.IsDBNull(reader.GetOrdinal("value")) ? null : reader.GetString(reader.GetOrdinal("value")),
                    OfficeId = reader.IsDBNull(reader.GetOrdinal("office_id")) ? null : reader.GetInt32(reader.GetOrdinal("office_id")),
                    IsActive = reader.IsDBNull(reader.GetOrdinal("is_active")) ? null : reader.GetBoolean(reader.GetOrdinal("is_active")),
                    CreatedOn = reader.IsDBNull(reader.GetOrdinal("created_on")) ? null : reader.GetDateTime(reader.GetOrdinal("created_on")),
                    CreatedBy = reader.IsDBNull(reader.GetOrdinal("created_by")) ? null : reader.GetInt32(reader.GetOrdinal("created_by")),
                    UpdatedBy = reader.IsDBNull(reader.GetOrdinal("updated_by")) ? null : reader.GetInt32(reader.GetOrdinal("updated_by")),
                    UpdatedOn = reader.IsDBNull(reader.GetOrdinal("updated_on")) ? null : reader.GetDateTime(reader.GetOrdinal("updated_on"))
                });
            }

            var grouped = list
                .GroupBy(x => new { x.InternalWoid, x.OperationId, x.ItemId, x.gradecode })
                .Select(g => new
                {
                    internalWoid = g.Key.InternalWoid,
                    operationId = g.Key.OperationId,
                    itemId = g.Key.ItemId,
                    gradecode = g.Key.gradecode,
                    specifications = g.Select(i => new
                    {
                        i.Id,
                        i.Specification,
                        i.Value,
                        i.CreatedOn,
                        i.CreatedBy,
                        i.UpdatedBy,
                        i.UpdatedOn
                    }).ToList()
                }).ToList();

            return Ok(grouped);
        }

        // GET itemIds by internalWoid
        [HttpGet("items-by-woid")]
        public async Task<IActionResult> GetItemIdsByInternalWoid([FromQuery] int internalWoid)
        {
            var itemIds = new List<int>();
            using var conn = new NpgsqlConnection(GetConnectionString());

            var query = @"
        SELECT DISTINCT item_id
        FROM planning.contruction
        WHERE internal_woid = @internal_woid 
          AND is_active = TRUE
          AND item_id IS NOT NULL";

            using var cmd = new NpgsqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@internal_woid", internalWoid);

            await conn.OpenAsync();
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                itemIds.Add(reader.GetInt32(reader.GetOrdinal("item_id")));
            }

            if (!itemIds.Any())
            {
                return NotFound(new { message = $"No active items found for internal_woid = {internalWoid}" });
            }

            return Ok(new { internalWoid, itemIds });
        }
        // ✅ GET all distinct grade codes by officeId
        [HttpGet("grade-codes")]
        public async Task<IActionResult> GetGradeCodes([FromQuery] int officeId)
        {
            var codes = new List<string>();
            using var conn = new NpgsqlConnection(GetConnectionString());

            var query = @"
        SELECT DISTINCT grade_code
        FROM planning.contruction
        WHERE office_id = @office_id 
          AND is_active = TRUE
          AND grade_code IS NOT NULL";

            using var cmd = new NpgsqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@office_id", officeId);

            await conn.OpenAsync();
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                codes.Add(reader.GetString(0));
            }

            return Ok(codes);
        }
        // ✅ GET all rows for a given grade code
        [HttpGet("by-gradecode")]
        public async Task<IActionResult> GetByGradeCode([FromQuery] string gradeCode, [FromQuery] int officeId)
        {
            var list = new List<ContructionDto>();
            using var conn = new NpgsqlConnection(GetConnectionString());

            var query = @"
        SELECT * 
        FROM planning.contruction
        WHERE grade_code = @grade_code
          AND office_id = @office_id
          AND is_active = TRUE";

            using var cmd = new NpgsqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@grade_code", gradeCode);
            cmd.Parameters.AddWithValue("@office_id", officeId);

            await conn.OpenAsync();
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                list.Add(new ContructionDto
                {
                    Id = reader.GetInt32(reader.GetOrdinal("id")),
                    InternalWoid = reader.IsDBNull(reader.GetOrdinal("internal_woid")) ? null : reader.GetInt32(reader.GetOrdinal("internal_woid")),
                    OperationId = reader.IsDBNull(reader.GetOrdinal("operation_id")) ? null : reader.GetInt32(reader.GetOrdinal("operation_id")),
                    ProductId = reader.IsDBNull(reader.GetOrdinal("product_id")) ? null : reader.GetInt32(reader.GetOrdinal("product_id")),
                    ItemId = reader.IsDBNull(reader.GetOrdinal("item_id")) ? null : reader.GetInt32(reader.GetOrdinal("item_id")),
                    Specification = reader.IsDBNull(reader.GetOrdinal("specification")) ? null : reader.GetString(reader.GetOrdinal("specification")),
                    gradecode = reader.IsDBNull(reader.GetOrdinal("grade_code")) ? null : reader.GetString(reader.GetOrdinal("grade_code")),
                    Value = reader.IsDBNull(reader.GetOrdinal("value")) ? null : reader.GetString(reader.GetOrdinal("value")),
                    OfficeId = reader.IsDBNull(reader.GetOrdinal("office_id")) ? null : reader.GetInt32(reader.GetOrdinal("office_id")),
                    IsActive = reader.IsDBNull(reader.GetOrdinal("is_active")) ? null : reader.GetBoolean(reader.GetOrdinal("is_active")),
                    CreatedOn = reader.IsDBNull(reader.GetOrdinal("created_on")) ? null : reader.GetDateTime(reader.GetOrdinal("created_on")),
                    CreatedBy = reader.IsDBNull(reader.GetOrdinal("created_by")) ? null : reader.GetInt32(reader.GetOrdinal("created_by")),
                    UpdatedBy = reader.IsDBNull(reader.GetOrdinal("updated_by")) ? null : reader.GetInt32(reader.GetOrdinal("updated_by")),
                    UpdatedOn = reader.IsDBNull(reader.GetOrdinal("updated_on")) ? null : reader.GetDateTime(reader.GetOrdinal("updated_on"))
                });
            }

            return Ok(list);
        }

    }
}
