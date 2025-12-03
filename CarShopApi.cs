using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using Azure.Identity;
using Azure.Security.KeyVault.Secrets;

namespace Company.Function
{
using System;
using System.Collections.Generic;
using System.Linq;

    public class Car
    {
        public string? Make { get; set; }
        public string? Model { get; set; }
        public string? Color { get; set; }
        public int Year { get; set; }
        public string? Vin { get; set; }
        public string? Description { get; set; }
        public bool? ClassicCar { get; set; }
        public bool? NeedsReview { get; set; }
        public bool? InvalidVin { get; set; }
    }

    public class CarShopApi
    {
        private readonly ILogger<CarShopApi> _logger;
        private readonly SqlCarRepository _repo;
        private readonly SecretClient? _secretClient;
        private readonly string _apiKeySecretName;
        private string? _apiKeyCache;
        private DateTimeOffset _apiKeyCacheExpiry;
        private const string ApiKeyHeader = "x-api-key";

        public CarShopApi(ILogger<CarShopApi> logger)
        {
            _logger = logger;
            var connStr = Environment.GetEnvironmentVariable("SqlDb") ??
                Environment.GetEnvironmentVariable("ConnectionStrings:SqlDb");
            _repo = new SqlCarRepository(connStr ?? throw new InvalidOperationException("SQL connection string not found."));
            _apiKeySecretName = Environment.GetEnvironmentVariable("API_KEY_SECRET_NAME") ?? "ApiKey";
            var keyVaultUri = Environment.GetEnvironmentVariable("KEY_VAULT_URI");
            if (!string.IsNullOrWhiteSpace(keyVaultUri))
            {
                try
                {
                    _secretClient = new SecretClient(new Uri(keyVaultUri), new DefaultAzureCredential());
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to initialize SecretClient for Key Vault at {uri}", keyVaultUri);
                }
            }
        }

        private bool IsAuthorized(HttpRequestData req)
        {
            var apiKeyHeader = req.Headers.TryGetValues(ApiKeyHeader, out var values) ? values.FirstOrDefault()?.Trim() : null;
            var apiKey = GetApiKey();
            // ...existing code...
            if (string.IsNullOrEmpty(apiKey))
            {
                _logger.LogWarning($"No API key configured in Key Vault or environment (API_KEY_SECRET_NAME={_apiKeySecretName}).");
                return false;
            }
            return apiKeyHeader == apiKey;
        }

        private string? GetApiKey()
        {
            // Only use Key Vault client to fetch & cache secret
            if (_secretClient != null)
            {
                if (_apiKeyCache != null && DateTimeOffset.UtcNow < _apiKeyCacheExpiry)
                    return _apiKeyCache;
                try
                {
                    var secret = _secretClient.GetSecret(_apiKeySecretName);
                    _apiKeyCache = secret.Value.Value;
                    _apiKeyCacheExpiry = DateTimeOffset.UtcNow.AddMinutes(5);
                    return _apiKeyCache;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error fetching ApiKey from Key Vault");
                }
            }
            // No fallback to environment
            return null;
        }

        [Function("CreateCar")]
        public async Task<HttpResponseData> CreateCar(
            [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "cars")] HttpRequestData req,
            FunctionContext executionContext)
        {
            if (!IsAuthorized(req))
            {
                _logger.LogWarning("UnauthorizedAccess: CreateCar from {RemoteIp}", req.Headers.GetValues("X-Forwarded-For").FirstOrDefault());
                var response = req.CreateResponse(HttpStatusCode.Unauthorized);
                await response.WriteAsJsonAsync(new { error = "Unauthorized" });
                return response;
            }
            var body = await req.ReadAsStringAsync();
            if (string.IsNullOrWhiteSpace(body))
            {
                var response = req.CreateResponse(HttpStatusCode.BadRequest);
                await response.WriteAsJsonAsync(new { error = "Request body is empty" });
                return response;
            }
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var car = JsonSerializer.Deserialize<Car>(body, options);
            if (car is null || string.IsNullOrWhiteSpace(car.Vin))
            {
                var response = req.CreateResponse(HttpStatusCode.BadRequest);
                await response.WriteAsJsonAsync(new { error = "Missing required fields" });
                return response;
            }
            var existing = await _repo.GetCarByVinAsync(car.Vin);
            if (existing != null)
            {
                var response = req.CreateResponse(HttpStatusCode.Conflict);
                await response.WriteAsJsonAsync(new { error = $"Car with VIN {car.Vin} already exists." });
                return response;
            }
            await _repo.AddCarAsync(car);
            _logger.LogInformation("CarCreated: VIN={Vin}, Make={Make}, Model={Model}", car.Vin, car.Make, car.Model);
            var created = req.CreateResponse(HttpStatusCode.Created);
            await created.WriteAsJsonAsync(car);
            return created;
        }

        [Function("GetCars")]
        public async Task<HttpResponseData> GetCars(
            [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "cars")] HttpRequestData req,
            FunctionContext executionContext)
        {
            if (!IsAuthorized(req))
            {
                var response = req.CreateResponse(HttpStatusCode.Unauthorized);
                await response.WriteAsJsonAsync(new { error = "Unauthorized" });
                return response;
            }
            var cars = await _repo.GetCarsAsync();
            var ok = req.CreateResponse(HttpStatusCode.OK);
            await ok.WriteAsJsonAsync(cars);
            return ok;
        }

        [Function("UpdateCar")]
        public async Task<HttpResponseData> UpdateCar(
            [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "cars/{vin}")] HttpRequestData req,
            string vin,
            FunctionContext executionContext)
        {
            if (!IsAuthorized(req))
            {
                _logger.LogWarning("UnauthorizedAccess: UpdateCar from {RemoteIp}", req.Headers.GetValues("X-Forwarded-For").FirstOrDefault());
                var response = req.CreateResponse(HttpStatusCode.Unauthorized);
                await response.WriteAsJsonAsync(new { error = "Unauthorized" });
                return response;
            }
            var existing = await _repo.GetCarByVinAsync(vin);
            if (existing == null)
            {
                var response = req.CreateResponse(HttpStatusCode.NotFound);
                await response.WriteAsJsonAsync(new { error = $"Car with VIN {vin} not found." });
                return response;
            }
            var body = await req.ReadAsStringAsync();
            if (string.IsNullOrWhiteSpace(body))
            {
                var response = req.CreateResponse(HttpStatusCode.BadRequest);
                await response.WriteAsJsonAsync(new { error = "Request body is empty" });
                return response;
            }
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var updated = JsonSerializer.Deserialize<Car>(body, options);
            if (updated is null)
            {
                var response = req.CreateResponse(HttpStatusCode.BadRequest);
                await response.WriteAsJsonAsync(new { error = "Invalid car data" });
                return response;
            }
            updated.Vin = vin;
            await _repo.UpdateCarAsync(updated);
            _logger.LogInformation("CarUpdated: VIN={Vin}", vin);
            var ok = req.CreateResponse(HttpStatusCode.OK);
            await ok.WriteAsJsonAsync(updated);
            return ok;
        }

        [Function("DeleteCar")]
        public async Task<HttpResponseData> DeleteCar(
            [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "cars/{vin}")] HttpRequestData req,
            string vin,
            FunctionContext executionContext)
        {
            if (!IsAuthorized(req))
            {
                _logger.LogWarning("UnauthorizedAccess: DeleteCar from {RemoteIp}", req.Headers.GetValues("X-Forwarded-For").FirstOrDefault());
                var response = req.CreateResponse(HttpStatusCode.Unauthorized);
                await response.WriteAsJsonAsync(new { error = "Unauthorized" });
                return response;
            }
            var existing = await _repo.GetCarByVinAsync(vin);
            if (existing == null)
            {
                var response = req.CreateResponse(HttpStatusCode.NotFound);
                await response.WriteAsJsonAsync(new { error = $"Car with VIN {vin} not found." });
                return response;
            }
            await _repo.DeleteCarAsync(vin);
            _logger.LogInformation("CarDeleted: VIN={Vin}", vin);
            var ok = req.CreateResponse(HttpStatusCode.OK);
            await ok.WriteAsJsonAsync(new { message = $"Car with VIN {vin} deleted." });
            return ok;
        }

        [Function("PurgeCars")]
        public async Task<HttpResponseData> PurgeCars(
            [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "cars/purge")] HttpRequestData req,
            FunctionContext executionContext)
        {
            if (!IsAuthorized(req))
            {
                _logger.LogWarning("UnauthorizedAccess: PurgeCars from {RemoteIp}", req.Headers.GetValues("X-Forwarded-For").FirstOrDefault());
                var response = req.CreateResponse(HttpStatusCode.Unauthorized);
                await response.WriteAsJsonAsync(new { error = "Unauthorized" });
                return response;
            }
            var cars = await _repo.GetCarsAsync();
            int count = cars.Count;
            foreach (var car in cars)
            {
                await _repo.DeleteCarAsync(car.Vin!);
            }
            _logger.LogInformation("CarsPurged: {Count} cars deleted", count);
            var ok = req.CreateResponse(HttpStatusCode.OK);
            await ok.WriteAsJsonAsync(new { message = $"Purged {count} cars." });
            return ok;
        }

        [Function("CountCars")]
        public async Task<HttpResponseData> CountCars(
            [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "cars/count")] HttpRequestData req,
            FunctionContext executionContext)
        {
            if (!IsAuthorized(req))
            {
                var response = req.CreateResponse(HttpStatusCode.Unauthorized);
                await response.WriteAsJsonAsync(new { error = "Unauthorized" });
                return response;
            }
            var cars = await _repo.GetCarsAsync();
            var ok = req.CreateResponse(HttpStatusCode.OK);
            await ok.WriteAsJsonAsync(new { count = cars.Count });
            return ok;
        }

        [Function("ValidateCar")]
        public async Task<HttpResponseData> ValidateCar(
            [HttpTrigger(AuthorizationLevel.Anonymous, "patch", Route = "cars/validate")] HttpRequestData req,
            FunctionContext executionContext)
        {
            if (!IsAuthorized(req))
            {
                _logger.LogWarning("UnauthorizedAccess: ValidateCar from {RemoteIp}", req.Headers.GetValues("X-Forwarded-For").FirstOrDefault());
                var response = req.CreateResponse(HttpStatusCode.Unauthorized);
                await response.WriteAsJsonAsync(new { error = "Unauthorized" });
                return response;
            }
            var cars = await _repo.GetCarsAsync();
            var nowYear = DateTime.UtcNow.Year;
            int updated = 0;
            foreach (var car in cars)
            {
                bool classicCar = car.Year <= nowYear - 20;
                bool needsReview = string.IsNullOrWhiteSpace(car.Description);
                bool invalidVin = string.IsNullOrWhiteSpace(car.Vin) || car.Vin.Length != 17;
                car.ClassicCar = classicCar;
                car.NeedsReview = needsReview;
                car.InvalidVin = invalidVin;
                await _repo.UpdateCarAsync(car);
                updated++;
            }
            var responseOk = req.CreateResponse(HttpStatusCode.OK);
            var timestamp = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
            _logger.LogInformation("ValidationTriggered: {Count} cars validated at {Timestamp}", updated, timestamp);
            await responseOk.WriteAsJsonAsync(new { updatedCars = updated, timestamp });
            return responseOk;
        }

    }
    }
