using System;
using System.Collections.Generic;
using System.Data;
using System.Threading.Tasks;
using Azure.Core;
using Azure.Identity;
using Microsoft.Data.SqlClient;

namespace Company.Function
{
    public class SqlCarRepository
    {
        private readonly string _connectionString;
        private static TokenCredential GetAppropriateCredential()
        {
            // Use AzureCliCredential locally, DefaultAzureCredential in Azure
            var env = Environment.GetEnvironmentVariable("AZURE_FUNCTIONS_ENVIRONMENT");
            if (string.Equals(env, "Development", StringComparison.OrdinalIgnoreCase))
            {
                return new Azure.Identity.AzureCliCredential();
            }
            return new DefaultAzureCredential();
        }
        private const string SqlScope = "https://database.windows.net";

        private async Task SetAccessTokenAsync(SqlConnection conn)
        {
            var credential = GetAppropriateCredential();
            var token = await credential.GetTokenAsync(
                new TokenRequestContext(new[] { $"{SqlScope}/.default" }), System.Threading.CancellationToken.None);
            conn.AccessToken = token.Token;
        }
        public SqlCarRepository(string connectionString)
        {
            _connectionString = connectionString;
        }

        public async Task AddCarAsync(Car car)
        {
            using var conn = new SqlConnection(_connectionString);
            await SetAccessTokenAsync(conn);
            using var cmd = new SqlCommand(@"INSERT INTO Cars (Vin, Make, Model, Color, Year, Description, ClassicCar, NeedsReview, InvalidVin) VALUES (@Vin, @Make, @Model, @Color, @Year, @Description, @ClassicCar, @NeedsReview, @InvalidVin)", conn);
            cmd.Parameters.AddWithValue("@Vin", car.Vin ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@Make", car.Make ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@Model", car.Model ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@Color", car.Color ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@Year", car.Year);
            cmd.Parameters.AddWithValue("@Description", car.Description ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@ClassicCar", (object?)car.ClassicCar ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@NeedsReview", (object?)car.NeedsReview ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@InvalidVin", (object?)car.InvalidVin ?? DBNull.Value);
            await conn.OpenAsync();
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task<List<Car>> GetCarsAsync()
        {
            var cars = new List<Car>();
            using var conn = new SqlConnection(_connectionString);
            await SetAccessTokenAsync(conn);
            using var cmd = new SqlCommand("SELECT Vin, Make, Model, Color, Year, Description, ClassicCar, NeedsReview, InvalidVin FROM Cars", conn);
            await conn.OpenAsync();
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                cars.Add(new Car
                {
                    Vin = reader["Vin"] as string,
                    Make = reader["Make"] as string,
                    Model = reader["Model"] as string,
                    Color = reader["Color"] as string,
                    Year = reader.GetInt32(reader.GetOrdinal("Year")),
                    Description = reader["Description"] as string,
                    ClassicCar = reader["ClassicCar"] != DBNull.Value ? (bool?)Convert.ToBoolean(reader["ClassicCar"]) : null,
                    NeedsReview = reader["NeedsReview"] != DBNull.Value ? (bool?)Convert.ToBoolean(reader["NeedsReview"]) : null,
                    InvalidVin = reader["InvalidVin"] != DBNull.Value ? (bool?)Convert.ToBoolean(reader["InvalidVin"]) : null
                });
            }
            return cars;
        }

        public async Task<Car?> GetCarByVinAsync(string vin)
        {
            using var conn = new SqlConnection(_connectionString);
            await SetAccessTokenAsync(conn);
            using var cmd = new SqlCommand("SELECT Vin, Make, Model, Color, Year, Description, ClassicCar, NeedsReview, InvalidVin FROM Cars WHERE Vin = @Vin", conn);
            cmd.Parameters.AddWithValue("@Vin", vin);
            await conn.OpenAsync();
            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return new Car
                {
                    Vin = reader["Vin"] as string,
                    Make = reader["Make"] as string,
                    Model = reader["Model"] as string,
                    Color = reader["Color"] as string,
                    Year = reader.GetInt32(reader.GetOrdinal("Year")),
                    Description = reader["Description"] as string,
                    ClassicCar = reader["ClassicCar"] != DBNull.Value ? (bool?)Convert.ToBoolean(reader["ClassicCar"]) : null,
                    NeedsReview = reader["NeedsReview"] != DBNull.Value ? (bool?)Convert.ToBoolean(reader["NeedsReview"]) : null,
                    InvalidVin = reader["InvalidVin"] != DBNull.Value ? (bool?)Convert.ToBoolean(reader["InvalidVin"]) : null
                };
            }
            return null;
        }

        public async Task UpdateCarAsync(Car car)
        {
            using var conn = new SqlConnection(_connectionString);
            await SetAccessTokenAsync(conn);
            using var cmd = new SqlCommand(@"UPDATE Cars SET Make = @Make, Model = @Model, Color = @Color, Year = @Year, Description = @Description, ClassicCar = @ClassicCar, NeedsReview = @NeedsReview, InvalidVin = @InvalidVin WHERE Vin = @Vin", conn);
            cmd.Parameters.AddWithValue("@Vin", car.Vin ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@Make", car.Make ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@Model", car.Model ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@Color", car.Color ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@Year", car.Year);
            cmd.Parameters.AddWithValue("@Description", car.Description ?? (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@ClassicCar", (object?)car.ClassicCar ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@NeedsReview", (object?)car.NeedsReview ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@InvalidVin", (object?)car.InvalidVin ?? DBNull.Value);
            await conn.OpenAsync();
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task DeleteCarAsync(string vin)
        {
            using var conn = new SqlConnection(_connectionString);
            await SetAccessTokenAsync(conn);
            using var cmd = new SqlCommand("DELETE FROM Cars WHERE Vin = @Vin", conn);
            cmd.Parameters.AddWithValue("@Vin", vin);
            await conn.OpenAsync();
            await cmd.ExecuteNonQueryAsync();
        }
    }
}
