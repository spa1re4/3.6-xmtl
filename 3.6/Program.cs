using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;
using CsvHelper;
using CsvHelper.Configuration;
using Npgsql;

class Program
{
    static async Task Main()
    {
        string connectionString = "Host=localhost;Port=5432;Username=postgres;Password=1234;Database=mydb";
        string xmlPath = "parse.xml";
        string csvPath = "orders.csv";

        try
        {
            await using var connection = new NpgsqlConnection(connectionString);
            await connection.OpenAsync();
            Console.WriteLine("Connected to PostgreSQL!");
            await CreateTransactionsTableAsync(connection);
            Console.WriteLine("Table 'transactions' is ready.");

            List<Transaction> transactions = ReadFromXml(xmlPath);
            Console.WriteLine($"XML loaded. Records found: {transactions.Count}");

            await ClearTransactionsTableAsync(connection);
            Console.WriteLine("Table 'transactions' cleared.");

            await InsertTransactionsAsync(connection, transactions);
            Console.WriteLine("XML data inserted successfully!");

            Console.WriteLine("\nFirst 5 XML records from file:");
            foreach (var t in transactions.Take(5))
            {
                Console.WriteLine($"{t.Id} | {t.Date:yyyy-MM-dd} | {t.Amount} | {t.Currency}");
            }
            await ReadTransactionsFromDbAsync(connection);
            await CreateOrdersTableAsync(connection);
            Console.WriteLine("\nTable 'orders' is ready.");

            List<Order> orders = ReadFromCsv(csvPath);
            Console.WriteLine($"CSV loaded. Records found: {orders.Count}");

            await ClearOrdersTableAsync(connection);
            Console.WriteLine("Table 'orders' cleared.");

            await InsertOrdersAsync(connection, orders);
            Console.WriteLine("CSV data inserted successfully!");

            Console.WriteLine("\nFirst 5 CSV records from file:");
            foreach (var o in orders.Take(5))
            {
                Console.WriteLine($"{o.OrderNumber} | {o.AcceptedAt} | {o.Status} | {o.Amount}");
            }

            await ReadOrdersFromDbAsync(connection);
        }
        catch (Exception ex)
        {
            Console.WriteLine("Error:");
            Console.WriteLine(ex.Message);
        }
    }

    static List<Transaction> ReadFromXml(string path)
    {
        var result = new List<Transaction>();

        XDocument doc = XDocument.Load(path);

        foreach (var record in doc.Descendants("record"))
        {
            var transaction = new Transaction
            {
                Id = (int)record.Attribute("id"),
                Date = (DateTime)record.Element("date"),
                Amount = (decimal)record.Element("amount"),
                Currency = (string)record.Element("currency")
            };

            result.Add(transaction);
        }

        return result;
    }

    static List<Order> ReadFromCsv(string path)
    {
        var result = new List<Order>();

        var config = new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            Delimiter = ";",
            HasHeaderRecord = true,
            BadDataFound = null,
            MissingFieldFound = null,
            HeaderValidated = null
        };

        using var reader = new StreamReader(path);
        using var csv = new CsvReader(reader, config);

        csv.Context.RegisterClassMap<OrderMap>();

        result.AddRange(csv.GetRecords<Order>());

        return result;
    }

    static async Task CreateTransactionsTableAsync(NpgsqlConnection connection)
    {
        string sql = @"
            CREATE TABLE IF NOT EXISTS transactions (
                id INTEGER PRIMARY KEY,
                date DATE NOT NULL,
                amount NUMERIC(10,2) NOT NULL,
                currency TEXT NOT NULL
            );
        ";

        await using var cmd = new NpgsqlCommand(sql, connection);
        await cmd.ExecuteNonQueryAsync();
    }

    static async Task ClearTransactionsTableAsync(NpgsqlConnection connection)
    {
        string sql = "TRUNCATE TABLE transactions;";

        await using var cmd = new NpgsqlCommand(sql, connection);
        await cmd.ExecuteNonQueryAsync();
    }

    static async Task InsertTransactionsAsync(NpgsqlConnection connection, List<Transaction> transactions)
    {
        string sql = @"
            INSERT INTO transactions (id, date, amount, currency)
            VALUES (@id, @date, @amount, @currency)
            ON CONFLICT (id) DO NOTHING;
        ";

        foreach (var t in transactions)
        {
            await using var cmd = new NpgsqlCommand(sql, connection);
            cmd.Parameters.AddWithValue("id", t.Id);
            cmd.Parameters.AddWithValue("date", t.Date);
            cmd.Parameters.AddWithValue("amount", t.Amount);
            cmd.Parameters.AddWithValue("currency", t.Currency);

            await cmd.ExecuteNonQueryAsync();
        }
    }

    static async Task ReadTransactionsFromDbAsync(NpgsqlConnection connection)
    {
        string sql = "SELECT id, date, amount, currency FROM transactions ORDER BY id LIMIT 5;";

        await using var cmd = new NpgsqlCommand(sql, connection);
        await using var reader = await cmd.ExecuteReaderAsync();

        Console.WriteLine("\nFirst 5 XML records from DB:");

        while (await reader.ReadAsync())
        {
            int id = reader.GetInt32(0);
            DateTime date = reader.GetDateTime(1);
            decimal amount = reader.GetDecimal(2);
            string currency = reader.GetString(3);

            Console.WriteLine($"{id} | {date:yyyy-MM-dd} | {amount} | {currency}");
        }
    }

    static async Task CreateOrdersTableAsync(NpgsqlConnection connection)
    {
        string sql = @"
            CREATE TABLE IF NOT EXISTS orders (
                order_number TEXT,
                accepted_at TIMESTAMP NULL,
                status TEXT,
                amount NUMERIC(12,2) NULL
            );
        ";

        await using var cmd = new NpgsqlCommand(sql, connection);
        await cmd.ExecuteNonQueryAsync();
    }

    static async Task ClearOrdersTableAsync(NpgsqlConnection connection)
    {
        string sql = "TRUNCATE TABLE orders;";

        await using var cmd = new NpgsqlCommand(sql, connection);
        await cmd.ExecuteNonQueryAsync();
    }

    static async Task InsertOrdersAsync(NpgsqlConnection connection, List<Order> orders)
    {
        string sql = @"
            INSERT INTO orders (order_number, accepted_at, status, amount)
            VALUES (@order_number, @accepted_at, @status, @amount);
        ";

        foreach (var o in orders)
        {
            await using var cmd = new NpgsqlCommand(sql, connection);

            cmd.Parameters.AddWithValue("order_number", (object?)o.OrderNumber ?? DBNull.Value);
            cmd.Parameters.AddWithValue("accepted_at", (object?)o.AcceptedAt ?? DBNull.Value);
            cmd.Parameters.AddWithValue("status", (object?)o.Status ?? DBNull.Value);
            cmd.Parameters.AddWithValue("amount", (object?)o.Amount ?? DBNull.Value);

            await cmd.ExecuteNonQueryAsync();
        }
    }

    static async Task ReadOrdersFromDbAsync(NpgsqlConnection connection)
    {
        string sql = "SELECT order_number, accepted_at, status, amount FROM orders LIMIT 5;";

        await using var cmd = new NpgsqlCommand(sql, connection);
        await using var reader = await cmd.ExecuteReaderAsync();

        Console.WriteLine("\nFirst 5 CSV records from DB:");

        while (await reader.ReadAsync())
        {
            string orderNumber = reader.IsDBNull(0) ? "" : reader.GetString(0);
            DateTime? acceptedAt = reader.IsDBNull(1) ? null : reader.GetDateTime(1);
            string status = reader.IsDBNull(2) ? "" : reader.GetString(2);
            decimal? amount = reader.IsDBNull(3) ? null : reader.GetDecimal(3);

            Console.WriteLine($"{orderNumber} | {acceptedAt} | {status} | {amount}");
        }
    }
}