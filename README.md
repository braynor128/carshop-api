# CarShop API

## Project Overview
CarShop API is an Azure Functions-based RESTful service for managing car records. It securely stores car data in Azure SQL, supports CRUD operations, and integrates with Azure Key Vault for API key authentication and Application Insights for monitoring.

## Setup Instructions

1. Install .NET 9 SDK and Azure Functions Core Tools if not already installed.
2. Configure `local.settings.json` with your Azure SQL connection string, Key Vault URI, and API key secret name.
3. To run locally, use:
   ```bash
   func start
   ```
4. To deploy to Azure, use:
   ```bash
   func azure functionapp publish <func-cars-api-prod>
   ```

## API Reference

### Create Car
- **POST** `/api/cars`
- Body: `{ "make": "...", "model": "...", "color": "...", "year": ..., "vin": "...", "description": "..." }`
- Header: `x-api-key: <your-api-key>`

### Get All Cars
- **GET** `/api/cars`
- Header: `x-api-key: <your-api-key>`

### Update Car
- **PUT** `/api/cars/{vin}`
- Body: `{ ...updated fields... }`
- Header: `x-api-key: <your-api-key>`

### Delete Car
- **DELETE** `/api/cars/{vin}`
- Header: `x-api-key: <your-api-key>`

### Purge Cars
- **POST** `/api/cars/purge`
- Header: `x-api-key: <your-api-key>`

### Count Cars
- **GET** `/api/cars/count`
- Header: `x-api-key: <your-api-key>`

### Validate Cars
- **PATCH** `/api/cars/validate`
- Header: `x-api-key: <your-api-key>`
