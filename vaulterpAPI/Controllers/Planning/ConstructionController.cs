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

        // GET by officeId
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
                    Value = reader.IsDBNull(reader.GetOrdinal("value")) ? null : reader.GetString(reader.GetOrdinal("value")),
                    OfficeId = reader.IsDBNull(reader.GetOrdinal("office_id")) ? null : reader.GetInt32(reader.GetOrdinal("office_id")),
                    IsActive = reader.IsDBNull(reader.GetOrdinal("is_active")) ? null : reader.GetBoolean(reader.GetOrdinal("is_active")),
                    CreatedOn = reader.IsDBNull(reader.GetOrdinal("created_on")) ? null : reader.GetDateTime(reader.GetOrdinal("created_on")),
                    CreatedBy = reader.IsDBNull(reader.GetOrdinal("created_by")) ? null : reader.GetInt32(reader.GetOrdinal("created_by")),
                    UpdatedBy = reader.IsDBNull(reader.GetOrdinal("updated_by")) ? null : reader.GetInt32(reader.GetOrdinal("updated_by")),
                    UpdatedOn = reader.IsDBNull(reader.GetOrdinal("updated_on")) ? null : reader.GetDateTime(reader.GetOrdinal("updated_on"))
                });
            }

            // Group by InternalWoid + OperationId + ProductId + ItemId
            var grouped = list
                .GroupBy(x => new { x.InternalWoid, x.OperationId, x.ProductId, x.ItemId })
                .Select(g => new
                {
                    internalWoid = g.Key.InternalWoid,
                    operationId = g.Key.OperationId,
                    productId = g.Key.ProductId,
                    itemId = g.Key.ItemId,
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

        // POST (insert list)
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] List<ContructionDto> dtoList)
        {
            using var conn = new NpgsqlConnection(GetConnectionString());
            await conn.OpenAsync();
            using var tx = await conn.BeginTransactionAsync();

            try
            {
                foreach (var dto in dtoList)
                {
                    var query = @"
                        INSERT INTO planning.contruction 
                        (internal_woid, operation_id, product_id, item_id, specification, value, office_id, is_active, created_by, created_on)
                        VALUES
                        (@internal_woid, @operation_id, @product_id, @item_id, @specification, @value, @office_id, TRUE, @created_by, NOW())";

                    using var cmd = new NpgsqlCommand(query, conn, tx);
                    cmd.Parameters.AddWithValue("@internal_woid", (object?)dto.InternalWoid ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@operation_id", (object?)dto.OperationId ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@product_id", (object?)dto.ProductId ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@item_id", (object?)dto.ItemId ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@specification", (object?)dto.Specification ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@value", (object?)dto.Value ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@office_id", (object?)dto.OfficeId ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@created_by", (object?)dto.CreatedBy ?? DBNull.Value);

                    await cmd.ExecuteNonQueryAsync();
                }

                await tx.CommitAsync();
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }

            // Return updated grouped data
            return await GetAllByOffice(dtoList.First().OfficeId ?? 0);
        }

        [HttpPut("{internalWoid}")]
        public async Task<IActionResult> Update(int internalWoid, [FromBody] List<ContructionDto> dtos)
        {
            if (dtos == null || !dtos.Any())
            {
                return BadRequest("No data provided");
            }

            using var conn = new NpgsqlConnection(GetConnectionString());
            await conn.OpenAsync();
            using var tx = await conn.BeginTransactionAsync();

            try
            {
                foreach (var dto in dtos)
                {
                    // Check if record exists for given keys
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
                    checkCmd.Parameters.AddWithValue("@operation_id", dto.OperationId);
                    checkCmd.Parameters.AddWithValue("@product_id", dto.ProductId);
                    checkCmd.Parameters.AddWithValue("@item_id", dto.ItemId);
                    checkCmd.Parameters.AddWithValue("@specification", dto.Specification ?? (object)DBNull.Value);

                    var exists = (long)await checkCmd.ExecuteScalarAsync() > 0;

                    if (dto.Value == null) // 👉 Treat null Value as DELETE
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
                        deleteCmd.Parameters.AddWithValue("@operation_id", dto.OperationId);
                        deleteCmd.Parameters.AddWithValue("@product_id", dto.ProductId);
                        deleteCmd.Parameters.AddWithValue("@item_id", dto.ItemId);
                        deleteCmd.Parameters.AddWithValue("@specification", dto.Specification ?? (object)DBNull.Value);

                        await deleteCmd.ExecuteNonQueryAsync();
                    }
                    else if (exists) // 👉 Update only Value, OfficeId, UpdatedBy
                    {
                        var updateQuery = @"
                    UPDATE planning.contruction
                    SET value = @value,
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
                        updateCmd.Parameters.AddWithValue("@operation_id", dto.OperationId);
                        updateCmd.Parameters.AddWithValue("@product_id", dto.ProductId);
                        updateCmd.Parameters.AddWithValue("@item_id", dto.ItemId);
                        updateCmd.Parameters.AddWithValue("@specification", dto.Specification ?? (object)DBNull.Value);
                        updateCmd.Parameters.AddWithValue("@value", dto.Value);
                        updateCmd.Parameters.AddWithValue("@office_id", dto.OfficeId ?? (object)DBNull.Value);
                        updateCmd.Parameters.AddWithValue("@updated_by", dto.UpdatedBy ?? (object)DBNull.Value);

                        await updateCmd.ExecuteNonQueryAsync();
                    }
                    else // 👉 Insert new record
                    {
                        var insertQuery = @"
                    INSERT INTO planning.contruction
                        (internal_woid, operation_id, product_id, item_id, specification, value, office_id, created_by, created_on, updated_by, updated_on, is_active)
                    VALUES
                        (@internal_woid, @operation_id, @product_id, @item_id, @specification, @value, @office_id, @created_by, NOW(), @updated_by, NOW(), 'true')";

                        using var insertCmd = new NpgsqlCommand(insertQuery, conn, tx);
                        insertCmd.Parameters.AddWithValue("@internal_woid", dto.InternalWoid);
                        insertCmd.Parameters.AddWithValue("@operation_id", dto.OperationId);
                        insertCmd.Parameters.AddWithValue("@product_id", dto.ProductId);
                        insertCmd.Parameters.AddWithValue("@item_id", dto.ItemId);
                        insertCmd.Parameters.AddWithValue("@specification", dto.Specification ?? (object)DBNull.Value);
                        insertCmd.Parameters.AddWithValue("@value", dto.Value);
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


        // DELETE by internal_woid (soft delete)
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

        // GET by itemId, internalWoid, operationId (grouped)
        [HttpGet("by-item")]
        public async Task<IActionResult> GetByItem(
            [FromQuery] int itemId,
            [FromQuery] int internalWoid,
            [FromQuery] int operationId)
        {
            var list = new List<ContructionDto>();
            using var conn = new NpgsqlConnection(GetConnectionString());

            var query = @"
        SELECT * 
        FROM planning.contruction
        WHERE item_id = @item_id 
          AND internal_woid = @internal_woid
          AND operation_id = @operation_id
          AND is_active = TRUE";

            using var cmd = new NpgsqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@item_id", itemId);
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
                    Value = reader.IsDBNull(reader.GetOrdinal("value")) ? null : reader.GetString(reader.GetOrdinal("value")),
                    OfficeId = reader.IsDBNull(reader.GetOrdinal("office_id")) ? null : reader.GetInt32(reader.GetOrdinal("office_id")),
                    IsActive = reader.IsDBNull(reader.GetOrdinal("is_active")) ? null : reader.GetBoolean(reader.GetOrdinal("is_active")),
                    CreatedOn = reader.IsDBNull(reader.GetOrdinal("created_on")) ? null : reader.GetDateTime(reader.GetOrdinal("created_on")),
                    CreatedBy = reader.IsDBNull(reader.GetOrdinal("created_by")) ? null : reader.GetInt32(reader.GetOrdinal("created_by")),
                    UpdatedBy = reader.IsDBNull(reader.GetOrdinal("updated_by")) ? null : reader.GetInt32(reader.GetOrdinal("updated_by")),
                    UpdatedOn = reader.IsDBNull(reader.GetOrdinal("updated_on")) ? null : reader.GetDateTime(reader.GetOrdinal("updated_on"))
                });
            }

            // ✅ Group by InternalWoid + OperationId + ItemId
            var grouped = list
                .GroupBy(x => new { x.InternalWoid, x.OperationId, x.ItemId })
                .Select(g => new
                {
                    internalWoid = g.Key.InternalWoid,
                    operationId = g.Key.OperationId,
                    itemId = g.Key.ItemId,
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


    }
}
