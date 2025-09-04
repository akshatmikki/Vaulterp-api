using Microsoft.AspNetCore.Mvc;
using Npgsql;
using vaulterpAPI.Models.Inventory;

namespace vaulterpAPI.Controllers.Inventory
{
    [Route("api/[controller]")]
    [ApiController]
    public class StockController : ControllerBase
    {
        private readonly IConfiguration _configuration;

        public StockController(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        private NpgsqlConnection GetConnection()
        {
            return new NpgsqlConnection(_configuration.GetConnectionString("DefaultConnection"));
        }

        // ✅ GET /api/stock/office?office_id=101
        [HttpGet("office")]
        public async Task<IActionResult> GetStockByOfficeId([FromQuery] int office_id)
        {
            var stockList = new List<StockDto>();

            await using var conn = GetConnection();
            await conn.OpenAsync();

            string query = @"
                SELECT 
                    s.stock_id, 
                    s.item_id, 
                    s.office_id, 
                    s.current_qty, 
                    s.min_qty,
                    i.name,
                    i.description,
                    i.category_id
                FROM 
                    inventory.stock s
                INNER JOIN 
                    inventory.item i ON s.item_id = i.id
                WHERE 
                    s.office_id = @office_id";

            await using var cmd = new NpgsqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@office_id", office_id);

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                stockList.Add(new StockDto
                {
                    stock_id = reader.GetInt32(0),
                    item_id = reader.GetInt32(1),
                    office_id = reader.GetInt32(2),
                    current_qty = reader.GetInt32(3),
                    min_qty = reader.GetInt32(4),
                    name = reader.GetString(5),
                    description = reader.GetString(6),
                    category_id = reader.GetInt32(7)
                });
            }

            return Ok(stockList);
        }

        // ✅ GET /api/stock/by-item?item_id=55
        [HttpGet("by-item")]
        public async Task<IActionResult> GetStockWithVendorByItem([FromQuery] int item_id)
        {
            var stockList = new List<StockWithVendorDto>();

            await using var conn = GetConnection();
            await conn.OpenAsync();

            string query = @"
        SELECT 
            po.po_number,
            s.stock_id, 
            s.item_id, 
            s.office_id, 
            s.current_qty, 
            s.min_qty,
            i.name,
            i.description,
            i.category_id,
            COALESCE(string_agg(DISTINCT v.name, ', '), '') AS vendor_names
        FROM 
            inventory.stock s
        INNER JOIN 
            inventory.item i ON s.item_id = i.id
        LEFT JOIN 
            inventory.purchaseorderitems pod ON pod.itemid = i.id
        LEFT JOIN 
            inventory.purchaseorder po ON po.id = pod.purchaseorderid
        LEFT JOIN 
            inventory.vendor v ON v.id = po.vendor_id
        WHERE 
            s.item_id = @item_id
        GROUP BY 
            s.stock_id, s.item_id, s.office_id, s.current_qty, s.min_qty,
            i.name, i.description, i.category_id, po.po_number";

            await using var cmd = new NpgsqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@item_id", item_id);

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                stockList.Add(new StockWithVendorDto
                {
                    po_number = reader.IsDBNull(0) ? null : reader.GetString(0),
                    stock_id = reader.GetInt32(1),
                    item_id = reader.GetInt32(2),
                    office_id = reader.GetInt32(3),
                    current_qty = reader.GetInt32(4),
                    min_qty = reader.GetInt32(5),
                    name = reader.GetString(6),
                    description = reader.GetString(7),
                    category_id = reader.GetInt32(8),
                    vendor_names = reader.GetString(9)
                });
            }

            return Ok(stockList);
        }

        [HttpPost("StockReturn")]
        public async Task<IActionResult> SaveQuantityReturned([FromBody] InventoryReturnDTO model)
        {
            if (model.OfficeId <= 0)
                return BadRequest(new { message = "❌ Office ID is required." });

            if (model.QuantityReturned <= 0)
                return BadRequest(new { message = "❌ Quantity Returned must be greater than zero." });

            await using var con = GetConnection();
            await con.OpenAsync();

            await using var transaction = await con.BeginTransactionAsync();

            try
            {
                // Step 1: Insert negative qty
                string insertQuery = @"
            INSERT INTO inventory.scanned_po_data 
                (po_number, item_name, item_id, quantity_received, received_on, quantity, scan_date_time,barcode_id)
            VALUES 
                (@PoNumber, @ItemName, @ItemId, @QuantityReceived, NOW(), @Quantity, @ScanDateTime,0);";

                await using (var insertCmd = new NpgsqlCommand(insertQuery, con, transaction))
                {
                    insertCmd.Parameters.AddWithValue("@PoNumber", model.PoNumber);
                    insertCmd.Parameters.AddWithValue("@ItemName", model.ItemName);
                    insertCmd.Parameters.AddWithValue("@ItemId", model.ItemId);
                    insertCmd.Parameters.AddWithValue("@Quantity", model.Quantity);
                    insertCmd.Parameters.AddWithValue("@ScanDateTime", model.ScanDateTime ?? DateTime.Now);
                    insertCmd.Parameters.AddWithValue("@QuantityReceived", -model.QuantityReturned);

                    await insertCmd.ExecuteNonQueryAsync();
                }

                // Step 2: Update stock
                string updateStockQuery = @"
            UPDATE inventory.stock
            SET current_qty = current_qty - @QtyReturned
            WHERE item_id = @ItemId AND office_id = @OfficeId;";

                await using (var updateCmd = new NpgsqlCommand(updateStockQuery, con, transaction))
                {
                    updateCmd.Parameters.AddWithValue("@QtyReturned", model.QuantityReturned);
                    updateCmd.Parameters.AddWithValue("@ItemId", model.ItemId);
                    updateCmd.Parameters.AddWithValue("@OfficeId", model.OfficeId);

                    await updateCmd.ExecuteNonQueryAsync();
                }

                await transaction.CommitAsync();

                return Ok(new
                {
                    message = $"✔ Quantity returned for PO {model.PoNumber}, Item {model.ItemName} saved successfully.",
                    poNumber = model.PoNumber,
                    itemId = model.ItemId,
                    officeId = model.OfficeId,
                    quantityReturned = model.QuantityReturned
                });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return StatusCode(500, new { message = "❌ Error processing request.", error = ex.Message });
            }
        }

        [HttpPost("addStock")]
        public async Task<IActionResult> AddStock([FromBody] AddStockDto stockDto)
        {
            using var conn = GetConnection();
            await conn.OpenAsync();

            var query = @"
        INSERT INTO inventory.stock (item_id, office_id, current_qty, min_qty)
        VALUES (@item_id, @office_id, @current_qty, 
                (SELECT min_stock_level FROM inventory.item WHERE id = @item_id))
        ON CONFLICT (item_id, office_id) 
        DO UPDATE SET 
            current_qty = stock.current_qty + EXCLUDED.current_qty,
            min_qty = EXCLUDED.min_qty;
    ";

            using var cmd = new NpgsqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@item_id", stockDto.item_id);
            cmd.Parameters.AddWithValue("@office_id", stockDto.office_id);
            cmd.Parameters.AddWithValue("@current_qty", stockDto.current_qty);

            var rows = await cmd.ExecuteNonQueryAsync();

            return Ok(new { Message = "Stock added/updated successfully", RowsAffected = rows });
        }

        [HttpGet("min-stock-all")]
        public async Task<IActionResult> GetMinStockLevelAll(
      [FromQuery] int office_id,
      [FromQuery] DateTime startDate,
      [FromQuery] DateTime endDate)
        {
            var result = new List<object>();

            await using var conn = GetConnection();
            await conn.OpenAsync();

            string query = @"
    WITH stock_movements AS (
        SELECT 
            s.item_id,
            SUM(s.quantity_received) OVER (
                PARTITION BY s.item_id ORDER BY s.received_on
                ROWS BETWEEN UNBOUNDED PRECEDING AND CURRENT ROW
            ) AS running_stock,
            s.received_on::date AS tx_date
        FROM inventory.scanned_po_data s
        WHERE s.received_on::date BETWEEN @startDate AND @endDate
    )
    SELECT 
        sm.item_id,
        i.name,
        i.office_id,
        MIN(sm.running_stock) AS min_stock_level
    FROM stock_movements sm
    JOIN inventory.item i ON sm.item_id = i.id
    WHERE i.office_id = @office_id
    GROUP BY sm.item_id, i.name, i.office_id
    ORDER BY sm.item_id;
    ";

            await using var cmd = new NpgsqlCommand(query, conn);
            cmd.Parameters.AddWithValue("@office_id", office_id);
            cmd.Parameters.AddWithValue("@startDate", startDate);
            cmd.Parameters.AddWithValue("@endDate", endDate);

            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                result.Add(new
                {
                    ItemId = reader.GetInt32(0),
                    ItemName = reader.GetString(1),
                    OfficeId = reader.GetInt32(2),
                    MinStockLevel = reader.IsDBNull(3) ? 0 : reader.GetInt32(3),
                    StartDate = startDate,
                    EndDate = endDate
                });
            }

            return Ok(result);
        }


    }
}
