using CIM.Repository.Entities;
using CIM.Repository.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Npgsql;
using System.Data;

namespace CIM.Repository.Implementations;

public class CustomerRepository : ICustomerRepository
{
    private readonly string _connectionString;
    private readonly ILogger<CustomerRepository> _logger;

    public CustomerRepository(IConfiguration configuration, ILogger<CustomerRepository> logger)
    {
        _connectionString = configuration["ConnectionStrings:DefaultConnection"]
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found in configuration.");
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<(List<Customer> Customers, int TotalCount)> GetCustomersAsync(
        int page,
        int pageSize,
        string sortBy,
        string sortDir,
        string? search)
    {
        _logger.LogInformation("Calling db function get_customers with Page={Page}, PageSize={PageSize}, SortBy={SortBy}, SortDir={SortDir}, Search={Search}",
            page, pageSize, sortBy, sortDir, search);

        var customers = new List<Customer>();
        int totalCount = 0;

        try
        {
            using (var connection = new NpgsqlConnection(_connectionString))
            {
                await connection.OpenAsync();

                var sql = "SELECT * FROM get_customers(@p_search_keyword, @p_sort_column, @p_sort_direction, @p_page_number, @p_page_size)";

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
                            customers.Add(MapReaderToCustomer(reader));

                            if (totalCount == 0)
                            {
                                totalCount = (int)reader.GetFieldValue<long>(reader.GetOrdinal("total_count"));
                            }
                        }
                    }
                }
            }

            _logger.LogInformation("db function get_customers completed successfully - returned {RowCount} customers, TotalCount={TotalCount}",
                customers.Count, totalCount);
        }
        catch (PostgresException ex)
        {
            _logger.LogError(ex, "Database error in get_customers stored procedure: SqlState={SqlState}, Message={Message}",
                ex.SqlState, ex.Message);
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error calling get_customers stored procedure");
            throw;
        }

        return (customers, totalCount);
    }

    public async Task<Customer?> GetCustomerByIdAsync(int id)
    {
        if (id <= 0)
            throw new ArgumentOutOfRangeException(nameof(id), "Customer ID must be greater than 0.");

        _logger.LogInformation("Calling db function get_customer_by_id with CustomerId={CustomerId}", id);

        try
        {
            using (var connection = new NpgsqlConnection(_connectionString))
            {
                await connection.OpenAsync();

                var sql = "SELECT * FROM get_customer_by_id(@p_id)";
                using (var command = new NpgsqlCommand(sql, connection))
                {
                    command.Parameters.AddWithValue("p_id", id);

                    using (var reader = await command.ExecuteReaderAsync())
                    {
                        if (await reader.ReadAsync())
                        {
                            var customer = MapReaderToCustomer(reader);
                            _logger.LogInformation("db function get_customer_by_id returned 1 row for CustomerId={CustomerId}", id);
                            return customer;
                        }
                    }
                }
            }

            _logger.LogInformation("db function get_customer_by_id returned 0 rows for CustomerId={CustomerId}", id);
        }
        catch (PostgresException ex)
        {
            _logger.LogError(ex, "Database error in get_customer_by_id stored procedure: CustomerId={CustomerId}, SqlState={SqlState}",
                id, ex.SqlState);
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error calling get_customer_by_id db function for CustomerId={CustomerId}", id);
            throw;
        }

        return null;
    }

    public async Task<Customer> CreateCustomerAsync(Customer customer)
    {
        if (customer == null)
            throw new ArgumentNullException(nameof(customer), "Customer cannot be null.");
        if (string.IsNullOrWhiteSpace(customer.Name))
            throw new ArgumentException("Customer Name is required.", nameof(customer));
        if (string.IsNullOrWhiteSpace(customer.Email))
            throw new ArgumentException("Customer Email is required.", nameof(customer));
        if (string.IsNullOrWhiteSpace(customer.Address))
            throw new ArgumentException("Customer Address is required.", nameof(customer));
        if (string.IsNullOrWhiteSpace(customer.PhoneNumber))
            throw new ArgumentException("Customer PhoneNumber is required.", nameof(customer));

        _logger.LogInformation("Calling db function create_customer with Email={Email}, Name={Name}",
            customer.Email, customer.Name);

        try
        {
            using (var connection = new NpgsqlConnection(_connectionString))
            {
                await connection.OpenAsync();

                var sql = "SELECT * FROM create_customer(@p_name, @p_address, @p_phone_number, @p_email)";
                using (var command = new NpgsqlCommand(sql, connection))
                {
                    command.Parameters.AddWithValue("p_name", customer.Name);
                    command.Parameters.AddWithValue("p_address", customer.Address);
                    command.Parameters.AddWithValue("p_phone_number", customer.PhoneNumber);
                    command.Parameters.AddWithValue("p_email", customer.Email);

                    using (var reader = await command.ExecuteReaderAsync())
                    {
                        if (await reader.ReadAsync())
                        {
                            customer.Id = reader.GetInt32(reader.GetOrdinal("id"));
                            _logger.LogInformation("Function create_customer completed successfully - created CustomerId={CustomerId}", customer.Id);
                        }
                    }
                }
            }
        }
        catch (PostgresException ex)
        {
            _logger.LogError(ex, "Database error in create_customer stored procedure: Email={Email}, SqlState={SqlState}",
                customer.Email, ex.SqlState);
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error calling create_customer db function for Email={Email}", customer.Email);
            throw;
        }

        return customer;
    }

    public async Task<bool> UpdateCustomerAsync(Customer customer)
    {
        if (customer == null)
            throw new ArgumentNullException(nameof(customer), "Customer cannot be null.");
        if (customer.Id <= 0)
            throw new ArgumentException("Customer ID must be greater than 0.", nameof(customer));
        if (string.IsNullOrWhiteSpace(customer.Name))
            throw new ArgumentException("Customer Name is required.", nameof(customer));
        if (string.IsNullOrWhiteSpace(customer.Email))
            throw new ArgumentException("Customer Email is required.", nameof(customer));
        if (string.IsNullOrWhiteSpace(customer.Address))
            throw new ArgumentException("Customer Address is required.", nameof(customer));
        if (string.IsNullOrWhiteSpace(customer.PhoneNumber))
            throw new ArgumentException("Customer PhoneNumber is required.", nameof(customer));

        _logger.LogInformation("Calling db function update_customer with CustomerId={CustomerId}, Email={Email}",
            customer.Id, customer.Email);

        try
        {
            using (var connection = new NpgsqlConnection(_connectionString))
            {
                await connection.OpenAsync();

                var sql = "SELECT * FROM update_customer(@p_id, @p_name, @p_address, @p_phone_number, @p_email)";
                using (var command = new NpgsqlCommand(sql, connection))
                {

                    command.Parameters.AddWithValue("p_id", customer.Id);
                    command.Parameters.AddWithValue("p_name", customer.Name);
                    command.Parameters.AddWithValue("p_address", customer.Address);
                    command.Parameters.AddWithValue("p_phone_number", customer.PhoneNumber);
                    command.Parameters.AddWithValue("p_email", customer.Email);

                    var updatedId = 0;
                    using (var reader = await command.ExecuteReaderAsync())
                    {
                        if (await reader.ReadAsync())
                        {
                            updatedId = reader.GetInt32(reader.GetOrdinal("id"));
                        }
                    }

                    return updatedId > 0;
                }
            }
        }
        catch (PostgresException ex)
        {
            _logger.LogError(ex, "Database error in update_customer stored procedure: CustomerId={CustomerId}, SqlState={SqlState}",
                customer.Id, ex.SqlState);
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error calling update_customer db function for CustomerId={CustomerId}", customer.Id);
            throw;
        }
    }

    public async Task<bool> SoftDeleteCustomerAsync(int id)
    {
        if (id <= 0)
            throw new ArgumentOutOfRangeException(nameof(id), "Customer ID must be greater than 0.");

        _logger.LogInformation("Calling db function soft_delete_customer with CustomerId={CustomerId}", id);

        try
        {
            using (var connection = new NpgsqlConnection(_connectionString))
            {
                await connection.OpenAsync();

                var sql = "SELECT soft_delete_customer(@p_id)";
                using (var command = new NpgsqlCommand(sql, connection))
                {
                    command.Parameters.AddWithValue("p_id", id);

                    var result = await command.ExecuteScalarAsync();
                    var success = result != null && (bool)result;

                    _logger.LogInformation("Function soft_delete_customer returned {Success} for CustomerId={CustomerId}",
                        success, id);

                    return success;
                }
            }
        }
        catch (PostgresException ex)
        {
            _logger.LogError(ex, "Database error in soft_delete_customer stored procedure: CustomerId={CustomerId}, SqlState={SqlState}",
                id, ex.SqlState);
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error calling soft_delete_customer db function for CustomerId={CustomerId}", id);
            throw;
        }
    }

    //public async Task<bool> EmailExistsAsync(string email, int? excludeCustomerId = null)
    //{
    //    if (string.IsNullOrWhiteSpace(email))
    //        throw new ArgumentException("Email cannot be null or empty.", nameof(email));

    //    using (var connection = new NpgsqlConnection(_connectionString))
    //    {
    //        await connection.OpenAsync();

    //        var sql = "SELECT email_exists(@p_email, @p_exclude_id)";
    //        using (var command = new NpgsqlCommand(sql, connection))
    //        {

    //            command.Parameters.AddWithValue("p_email", email);
    //            command.Parameters.AddWithValue("p_exclude_customer_id", (object?)excludeCustomerId ?? DBNull.Value);

    //            var result = await command.ExecuteScalarAsync();
    //            return result != null && Convert.ToBoolean(result);
    //        }
    //    }
    //}

    public async Task<List<Customer>> GetCustomersDropdownAsync()
    {
        var customers = new List<Customer>();

        using (var connection = new NpgsqlConnection(_connectionString))
        {
            await connection.OpenAsync();

            var sql = "SELECT * FROM get_customers_dropdown()";
            using (var command = new NpgsqlCommand(sql, connection))
            {
                using (var reader = await command.ExecuteReaderAsync())
                {
                    while (await reader.ReadAsync())
                    {
                        customers.Add(new Customer
                        {
                            Id = reader.GetInt32(reader.GetOrdinal("id")),
                            Name = reader.GetString(reader.GetOrdinal("name"))
                        });
                    }
                }
            }
        }

        return customers;
    }

    private static Customer MapReaderToCustomer(NpgsqlDataReader reader)
    {
        return new Customer
        {
            Id = reader.GetInt32(reader.GetOrdinal("id")),
            Name = reader.GetString(reader.GetOrdinal("name")),
            Address = reader.GetString(reader.GetOrdinal("address")),
            PhoneNumber = reader.GetString(reader.GetOrdinal("phone_number")),
            Email = reader.GetString(reader.GetOrdinal("email")),
            CreatedAt = reader.GetDateTime(reader.GetOrdinal("created_at")),
            UpdatedAt = reader.GetDateTime(reader.GetOrdinal("updated_at")),
            IsDeleted = reader.GetBoolean(reader.GetOrdinal("is_deleted"))
        };
    }
}
