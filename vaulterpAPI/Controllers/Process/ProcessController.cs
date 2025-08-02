using Microsoft.AspNetCore.Mvc;
using Npgsql;
using vaulterpAPI.Models.Process;

namespace vaulterpAPI.Controllers.Process
{
    [Route("api/[controller]")]
    [ApiController]
    public class ProcessController : ControllerBase
    {
        private readonly IConfiguration _configuration;

        public ProcessController(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        private NpgsqlConnection GetConnection()
        {
            return new NpgsqlConnection(_configuration.GetConnectionString("DefaultConnection"));
        }

        [HttpPost("create")]
        public async Task<IActionResult> CreateProcessWithOperations([FromBody] ProcessWithOperationsDto data)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();
            await using var transaction = await conn.BeginTransactionAsync();

            try
            {
                const string insertProcess = @"
                    INSERT INTO master.process_master
                    (process_name, office_id, is_active, created_by, created_on)
                    VALUES (@name, @office, true, @createdBy, CURRENT_TIMESTAMP)
                    RETURNING process_id";

                var processCmd = new NpgsqlCommand(insertProcess, conn, transaction);
                processCmd.Parameters.AddWithValue("@name", data.ProcessName);
                processCmd.Parameters.AddWithValue("@office", data.OfficeId);
                processCmd.Parameters.AddWithValue("@createdBy", data.CreatedBy);

                var processId = (int)await processCmd.ExecuteScalarAsync();

                foreach (var op in data.Operations)
                {
                    const string insertOp = @"
                        INSERT INTO planning.process_operations
                        (process_id, operation_id, step_order, office_id, is_active, created_by, created_on)
                        VALUES (@pid, @opid, @step, @office, true, @createdBy, CURRENT_TIMESTAMP)";

                    var opCmd = new NpgsqlCommand(insertOp, conn, transaction);
                    opCmd.Parameters.AddWithValue("@pid", processId);
                    opCmd.Parameters.AddWithValue("@opid", op.OperationId);
                    opCmd.Parameters.AddWithValue("@step", op.StepOrder);
                    opCmd.Parameters.AddWithValue("@office", data.OfficeId);
                    opCmd.Parameters.AddWithValue("@createdBy", data.CreatedBy);

                    await opCmd.ExecuteNonQueryAsync();
                }

                await transaction.CommitAsync();

                return Ok(new
                {
                    Message = "Process and operations created successfully",
                    ProcessId = processId
                });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return StatusCode(500, new { Error = ex.Message });
            }
        }

        [HttpGet("all")]
        public async Task<IActionResult> GetAllProcessesByOffice([FromQuery] int officeId)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();

            var results = new List<ProcessWithOperationsDto>();

            try
            {
                // Step 1: Get all active processes for the given office
                const string processQuery = @"
            SELECT process_id, process_name, office_id, created_by
            FROM master.process_master
            WHERE is_active = true AND office_id = @officeId";

                var processCmd = new NpgsqlCommand(processQuery, conn);
                processCmd.Parameters.AddWithValue("@officeId", officeId);
                var processReader = await processCmd.ExecuteReaderAsync();

                var processDict = new Dictionary<int, ProcessWithOperationsDto>();

                while (await processReader.ReadAsync())
                {
                    var processId = processReader.GetInt32(0);

                    processDict[processId] = new ProcessWithOperationsDto
                    {
                        ProcessName = processReader.GetString(1),
                        OfficeId = processReader.GetInt32(2),
                        CreatedBy = processReader.GetInt32(3),
                        Operations = new List<OperationDto>()
                    };
                }

                await processReader.CloseAsync();

                if (processDict.Count == 0)
                    return Ok(results); // No processes found

                // Step 2: Get all active operations for those processes
                const string operationsQuery = @"
            SELECT process_id, operation_id, step_order
            FROM planning.process_operations
            WHERE is_active = true AND office_id = @officeId";

                var opsCmd = new NpgsqlCommand(operationsQuery, conn);
                opsCmd.Parameters.AddWithValue("@officeId", officeId);
                var opsReader = await opsCmd.ExecuteReaderAsync();

                while (await opsReader.ReadAsync())
                {
                    var processId = opsReader.GetInt32(0);
                    if (processDict.ContainsKey(processId))
                    {
                        processDict[processId].Operations.Add(new OperationDto
                        {
                            OperationId = opsReader.GetInt32(1),
                            StepOrder = opsReader.GetInt32(2)
                        });
                    }
                }

                results.AddRange(processDict.Values);

                return Ok(results);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Error = ex.Message });
            }
        }

        [HttpGet("{processId}")]
        public async Task<IActionResult> GetProcessWithOperations(int processId)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();

            var result = new ProcessWithOperationsDto();
            result.Operations = new List<OperationDto>();

            try
            {
                // Step 1: Fetch process_master
                const string processQuery = @"
            SELECT process_name, office_id, created_by
            FROM master.process_master
            WHERE is_active = true AND process_id = @pid";

                var processCmd = new NpgsqlCommand(processQuery, conn);
                processCmd.Parameters.AddWithValue("@pid", processId);

                await using var processReader = await processCmd.ExecuteReaderAsync();

                if (!processReader.HasRows)
                    return NotFound($"Process with ID {processId} not found.");

                if (await processReader.ReadAsync())
                {
                    result.ProcessName = processReader.GetString(0);
                    result.OfficeId = processReader.GetInt32(1);
                    result.CreatedBy = processReader.GetInt32(2);
                }

                await processReader.CloseAsync(); // Close before issuing a new command

                // Step 2: Fetch process_operations
                const string opsQuery = @"
            SELECT operation_id, step_order
            FROM planning.process_operations
            WHERE is_active = true AND process_id = @pid
            ORDER BY step_order";

                var opsCmd = new NpgsqlCommand(opsQuery, conn);
                opsCmd.Parameters.AddWithValue("@pid", processId);

                await using var opsReader = await opsCmd.ExecuteReaderAsync();

                while (await opsReader.ReadAsync())
                {
                    result.Operations.Add(new OperationDto
                    {
                        OperationId = opsReader.GetInt32(0),
                        StepOrder = opsReader.GetInt32(1)
                    });
                }

                return Ok(result);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Error = ex.Message });
            }
        }

        [HttpPut("{processId}")]
        public async Task<IActionResult> UpdateProcessOperations(int processId, [FromBody] ProcessWithOperationsDto data)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();
            await using var transaction = await conn.BeginTransactionAsync();

            try
            {
                // 1. Get existing active operation_ids for this process
                var getExistingCmd = new NpgsqlCommand(@"
            SELECT operation_id FROM planning.process_operations
            WHERE process_id = @processId AND is_active = true", conn, transaction);
                getExistingCmd.Parameters.AddWithValue("@processId", processId);

                var existingOperationIds = new HashSet<int>();
                await using (var reader = await getExistingCmd.ExecuteReaderAsync())
                {
                    while (await reader.ReadAsync())
                        existingOperationIds.Add(reader.GetInt32(0));
                }

                // 2. Determine incoming operation IDs
                var incomingOps = data.Operations ?? new List<OperationDto>();
                var incomingOpIds = incomingOps.Select(op => op.OperationId).ToHashSet();

                // 3. Deactivate operations not in the incoming list
                var toRemove = existingOperationIds.Except(incomingOpIds).ToList();
                foreach (var opId in toRemove)
                {
                    var deactivateCmd = new NpgsqlCommand(@"
                UPDATE planning.process_operations
                SET is_active = false,
                    updated_by = @updatedBy,
                    updated_on = CURRENT_TIMESTAMP
                WHERE process_id = @processId AND operation_id = @opId", conn, transaction);

                    deactivateCmd.Parameters.AddWithValue("@processId", processId);
                    deactivateCmd.Parameters.AddWithValue("@opId", opId);
                    deactivateCmd.Parameters.AddWithValue("@updatedBy", data.CreatedBy);

                    await deactivateCmd.ExecuteNonQueryAsync();
                }

                // 4. Insert new operations not already present
                var toAdd = incomingOpIds.Except(existingOperationIds).ToList();
                foreach (var op in incomingOps.Where(op => toAdd.Contains(op.OperationId)))
                {
                    var insertCmd = new NpgsqlCommand(@"
                INSERT INTO planning.process_operations
                (process_id, operation_id, step_order, office_id, is_active, created_by, created_on)
                VALUES (@pid, @opid, @step, @office, true, @createdBy, CURRENT_TIMESTAMP)", conn, transaction);

                    insertCmd.Parameters.AddWithValue("@pid", processId);
                    insertCmd.Parameters.AddWithValue("@opid", op.OperationId);
                    insertCmd.Parameters.AddWithValue("@step", op.StepOrder);
                    insertCmd.Parameters.AddWithValue("@office", data.OfficeId);
                    insertCmd.Parameters.AddWithValue("@createdBy", data.CreatedBy);

                    await insertCmd.ExecuteNonQueryAsync();
                }

                await transaction.CommitAsync();

                return Ok(new { Message = "Process operations updated successfully." });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return StatusCode(500, new { Error = ex.Message });
            }
        }

        [HttpDelete("{processId}")]
        public async Task<IActionResult> SoftDeleteProcess(int processId)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();
            await using var transaction = await conn.BeginTransactionAsync();

            try
            {
                // Step 1: Set is_active = false in process_master
                const string deleteProcessQuery = @"
            UPDATE master.process_master
            SET is_active = false
                updated_on = CURRENT_TIMESTAMP
            WHERE process_id = @processId";

                var processCmd = new NpgsqlCommand(deleteProcessQuery, conn, transaction);
                processCmd.Parameters.AddWithValue("@processId", processId);
                await processCmd.ExecuteNonQueryAsync();

                // Step 2: Set is_active = false in process_operations
                const string deleteOpsQuery = @"
            UPDATE planning.process_operations
            SET is_active = false
                updated_on = CURRENT_TIMESTAMP
            WHERE process_id = @processId";

                var opsCmd = new NpgsqlCommand(deleteOpsQuery, conn, transaction);
                opsCmd.Parameters.AddWithValue("@processId", processId);
                await opsCmd.ExecuteNonQueryAsync();

                await transaction.CommitAsync();

                return Ok(new { Message = "Process and related operations deactivated successfully." });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return StatusCode(500, new { Error = ex.Message });
            }
        }

    }
}
