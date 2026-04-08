using CIM.Repository.Entities;
using CIM.Repository.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Npgsql;
using System.Data;

namespace CIM.Repository.Implementations;

public class InvoiceRepository : IInvoiceRepository
{
    private readonly string _connectionString;
    private readonly ILogger<InvoiceRepository> _logger;

    public InvoiceRepository(IConfiguration configuration, ILogger<InvoiceRepository> logger)
    {
        _connectionString = configuration["ConnectionStrings:DefaultConnection"]
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found in configuration.");
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<(List<Invoice> Invoices, int TotalCount)> GetInvoicesAsync(
        int page,
        int pageSize,
        string sortBy,
        string sortDir,
        string? search)
    {
      
        _logger.LogInformation("Calling stored procedure get_invoices with Page={Page}, PageSize={PageSize}, SortBy={SortBy}, SortDir={SortDir}, Search={Search}",
            page, pageSize, sortBy, sortDir, search);

        var invoices = new List<Invoice>();
        int totalCount = 0;

        try
        {
            using (var connection = new NpgsqlConnection(_connectionString))
            {
                await connection.OpenAsync();

                var sql = "SELECT * FROM get_invoices(@p_search_keyword, @p_sort_column, @p_sort_direction, @p_page_number, @p_page_size)";
                
                using (var command = new NpgsqlCommand(sql, connection))
                    {
                    command.Parameters.AddWithValue("p_search_keyword", (object?)search ?? DBNull.Value);
                    command.Parameters.AddWithValue("p_sort_column", sortBy ?? "Id");
                    command.Parameters.AddWithValue("p_sort_direction", sortDir ?? "ASC");
                    command.Parameters.AddWithValue("p_page_number", page);
                    command.Parameters.AddWithValue("p_page_size", pageSize);

                    using (var reader = await command.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            invoices.Add(MapReaderToInvoice(reader));
                            
                            if (totalCount == 0)
                            {
                                totalCount = (int)reader.GetFieldValue<long>(reader.GetOrdinal("total_count"));
                            }
                        }
                    }
                }
            }

            _logger.LogInformation("Stored procedure get_invoices completed successfully - returned {RowCount} invoices, TotalCount={TotalCount}",
                invoices.Count, totalCount);
        }
        catch (PostgresException ex)
        {
            _logger.LogError(ex, "Database error in get_invoices stored procedure: SqlState={SqlState}, Message={Message}",
                ex.SqlState, ex.Message);
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error calling get_invoices stored procedure");
            throw;
        }

        return (invoices, totalCount);
    }

    public async Task<Invoice?> GetInvoiceByIdAsync(int id)
    {
        _logger.LogInformation("Calling stored procedure get_invoice_by_id with InvoiceId={InvoiceId}", id);

        Invoice? invoice = null;
        var lines = new List<InvoiceLine>();

        try
        {
            using (var connection = new NpgsqlConnection(_connectionString))
            {
                await connection.OpenAsync();

                var sql = "SELECT * FROM get_invoice_by_id(@p_id)";
                using (var command = new NpgsqlCommand(sql, connection))
                {
                    command.Parameters.AddWithValue("p_id", id);

                    using (var reader = await command.ExecuteReaderAsync())
                    {
                        if (await reader.ReadAsync())
                        {
                            invoice = MapReaderToInvoice(reader);
                            
                            var linesJson = reader.GetString(reader.GetOrdinal("lines"));
                            if (!string.IsNullOrEmpty(linesJson) && linesJson != "[]")
                            {
                                var linesArray = System.Text.Json.JsonDocument.Parse(linesJson).RootElement;
                                foreach (var lineElement in linesArray.EnumerateArray())
                                {
                                    lines.Add(new InvoiceLine
                                    {
                                        LineId = lineElement.GetProperty("LineId").GetInt32(),
                                        InvoiceId = lineElement.GetProperty("InvoiceId").GetInt32(),
                                        Description = lineElement.GetProperty("Description").GetString() ?? string.Empty,
                                        Quantity = lineElement.GetProperty("Quantity").GetDecimal(),
                                        UnitPrice = lineElement.GetProperty("UnitPrice").GetDecimal(),
                                        LineTotal = lineElement.GetProperty("LineTotal").GetDecimal()
                                    });
                                }
                            }
                        }
                    }
                }
            }

            if (invoice != null)
            {
                invoice.Lines = lines;
                _logger.LogInformation("Stored procedure get_invoice_by_id returned invoice with {LineCount} lines for InvoiceId={InvoiceId}",
                    lines.Count, id);
            }
            else
            {
                _logger.LogInformation("Stored procedure get_invoice_by_id returned 0 rows for InvoiceId={InvoiceId}", id);
            }
        }
        catch (PostgresException ex)
        {
            _logger.LogError(ex, "Database error in get_invoice_by_id stored procedure: InvoiceId={InvoiceId}, SqlState={SqlState}",
                id, ex.SqlState);
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error calling get_invoice_by_id stored procedure for InvoiceId={InvoiceId}", id);
            throw;
        }

        return invoice;
    }

    public async Task<Invoice> CreateInvoiceAsync(Invoice invoice)
    {

        _logger.LogInformation("Calling function create_invoice with CustomerId={CustomerId}, LineCount={LineCount}",
            invoice.CustomerId, invoice.Lines.Count);

        try
        {
            using (var connection = new NpgsqlConnection(_connectionString))
            {
                await connection.OpenAsync();

                var linesJson = System.Text.Json.JsonSerializer.Serialize(invoice.Lines.Select(line => new
                {
                    Description = line.Description,
                    Quantity = line.Quantity,
                    UnitPrice = line.UnitPrice
                }));

                var sql = "SELECT * FROM create_invoice(@p_customer_id, @p_customer_name, @p_invoice_date, @p_terms, @p_lines::jsonb)";
                using (var command = new NpgsqlCommand(sql, connection))
                {
                    command.Parameters.AddWithValue("p_id", invoice.Id);
                    command.Parameters.AddWithValue("p_customer_id", invoice.CustomerId);

                    var nameParam = command.Parameters.Add("p_customer_name", NpgsqlTypes.NpgsqlDbType.Varchar);
                    nameParam.Value = invoice.CustomerName ?? string.Empty;

                    var dateParam = command.Parameters.Add("p_invoice_date", NpgsqlTypes.NpgsqlDbType.Timestamp);
                    dateParam.Value = DateTime.SpecifyKind(invoice.InvoiceDate, DateTimeKind.Unspecified);

                    command.Parameters.AddWithValue("p_terms", invoice.Terms);
                    command.Parameters.AddWithValue("p_lines", linesJson);
                    using (var reader = await command.ExecuteReaderAsync())
                    {
                        if (await reader.ReadAsync())
                        {
                            invoice.Id = reader.GetInt32(reader.GetOrdinal("id"));
                            invoice.InvoiceNumber = reader.GetString(reader.GetOrdinal("invoice_number"));
                            invoice.DueDate = reader.GetDateTime(reader.GetOrdinal("due_date"));
                            invoice.TotalAmount = reader.GetDecimal(reader.GetOrdinal("total_amount"));
                            invoice.CreatedAt = reader.GetDateTime(reader.GetOrdinal("created_at"));
                            invoice.UpdatedAt = reader.GetDateTime(reader.GetOrdinal("updated_at"));
                            
                            _logger.LogInformation("Function create_invoice completed successfully - created InvoiceId={InvoiceId} with InvoiceNumber={InvoiceNumber}",
                                invoice.Id, invoice.InvoiceNumber);
                        }
                        else
                        {
                            throw new InvalidOperationException("Failed to create invoice. Function did not return a row.");
                        }
                    }
                }
            }
        }
        catch (PostgresException ex)
        {
            _logger.LogError(ex, "Database error in create_invoice stored procedure: InvoiceNumber={InvoiceNumber}, SqlState={SqlState}",
                invoice.InvoiceNumber, ex.SqlState);
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error calling create_invoice stored procedure for InvoiceNumber={InvoiceNumber}",
                invoice.InvoiceNumber);
            throw;
        }

        return invoice;
    }

    public async Task<bool> UpdateInvoiceAsync(Invoice invoice)
    {
       
        using (var connection = new NpgsqlConnection(_connectionString))
        {
            await connection.OpenAsync();

            var linesJson = System.Text.Json.JsonSerializer.Serialize(invoice.Lines.Select(line => new
            {
                Description = line.Description,
                Quantity = line.Quantity,
                UnitPrice = line.UnitPrice
            }));

            var sql = "SELECT * FROM update_invoice(@p_id, @p_customer_id, @p_customer_name, @p_invoice_date, @p_terms, @p_lines::jsonb)";
            using (var command = new NpgsqlCommand(sql, connection))
            {
                command.Parameters.AddWithValue("p_id", invoice.Id);
                command.Parameters.AddWithValue("p_customer_id", invoice.CustomerId);

                var nameParam = command.Parameters.Add("p_customer_name", NpgsqlTypes.NpgsqlDbType.Varchar);
                nameParam.Value = invoice.CustomerName ?? string.Empty;

                var dateParam = command.Parameters.Add("p_invoice_date", NpgsqlTypes.NpgsqlDbType.Timestamp);
                dateParam.Value = DateTime.SpecifyKind(invoice.InvoiceDate, DateTimeKind.Unspecified);

                command.Parameters.AddWithValue("p_terms", invoice.Terms);
                command.Parameters.AddWithValue("p_lines", linesJson);

                using (var reader = await command.ExecuteReaderAsync())
                {
                    if (await reader.ReadAsync())
                    {
                        invoice.DueDate = reader.GetDateTime(reader.GetOrdinal("due_date"));
                        invoice.TotalAmount = reader.GetDecimal(reader.GetOrdinal("total_amount"));
                        invoice.UpdatedAt = reader.GetDateTime(reader.GetOrdinal("updated_at"));
                        return true;
                    }
                    return false;
                }
            }
        }
    }

    public async Task<bool> SoftDeleteInvoiceAsync(int id)
    {
        if (id <= 0)
            throw new ArgumentOutOfRangeException(nameof(id), "Invoice ID must be greater than 0.");

        _logger.LogInformation("Calling stored procedure soft_delete_invoice with InvoiceId={InvoiceId}", id);

        try
        {
            using (var connection = new NpgsqlConnection(_connectionString))
            {
                await connection.OpenAsync();

                var sql = "SELECT soft_delete_invoice(@p_id)";
                using (var command = new NpgsqlCommand(sql, connection))
                {
                    command.Parameters.AddWithValue("p_id", id);

                    var result = await command.ExecuteScalarAsync();
                    var success = result != null && (bool)result;
                    
                    _logger.LogInformation("Function soft_delete_invoice returned {Success} for InvoiceId={InvoiceId}",
                        success, id);
                    
                    return success;
                }
            }
        }
        catch (PostgresException ex)
        {
            _logger.LogError(ex, "Database error in soft_delete_invoice stored procedure: InvoiceId={InvoiceId}, SqlState={SqlState}",
                id, ex.SqlState);
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error calling soft_delete_invoice stored procedure for InvoiceId={InvoiceId}", id);
            throw;
        }
    }

    public async Task<string> GenerateInvoiceNumberAsync()
    {
        _logger.LogInformation("Calling stored procedure generate_invoice_number");

        try
        {
            using (var connection = new NpgsqlConnection(_connectionString))
            {
                await connection.OpenAsync();

                var sql = "SELECT generate_invoice_number()";
                using (var command = new NpgsqlCommand(sql, connection))
                {

                    var result = await command.ExecuteScalarAsync();
                    if (result == null || string.IsNullOrWhiteSpace(result.ToString()))
                    {
                        throw new InvalidOperationException("Failed to generate invoice number. Stored procedure did not return a valid value.");
                    }

                    var invoiceNumber = result.ToString()!;
                    _logger.LogInformation("Stored procedure generate_invoice_number returned: {InvoiceNumber}", invoiceNumber);
                    
                    return invoiceNumber;
                }
            }
        }
        catch (PostgresException ex)
        {
            _logger.LogError(ex, "Database error in generate_invoice_number stored procedure: SqlState={SqlState}", ex.SqlState);
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error calling generate_invoice_number stored procedure");
            throw;
        }
    }

    private static Invoice MapReaderToInvoice(NpgsqlDataReader reader)
    {
        return new Invoice
        {
            Id = reader.GetInt32(reader.GetOrdinal("id")),
            InvoiceNumber = reader.GetString(reader.GetOrdinal("invoice_number")),
            CustomerId = reader.GetInt32(reader.GetOrdinal("customer_id")),
            CustomerName = reader.IsDBNull(reader.GetOrdinal("customer_name"))
                ? string.Empty
                : reader.GetString(reader.GetOrdinal("customer_name")),
            InvoiceDate = reader.GetDateTime(reader.GetOrdinal("invoice_date")),
            DueDate = reader.GetDateTime(reader.GetOrdinal("due_date")),
            Terms = reader.GetInt32(reader.GetOrdinal("terms")),
            TotalAmount = reader.GetDecimal(reader.GetOrdinal("total_amount")),
            CreatedAt = reader.GetDateTime(reader.GetOrdinal("created_at")),
            UpdatedAt = reader.GetDateTime(reader.GetOrdinal("updated_at")),
            IsDeleted = reader.GetBoolean(reader.GetOrdinal("is_deleted"))
        };
    }

}
