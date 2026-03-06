# 📦 Parcel Tracking API

A production-grade RESTful API for parcel registration, tracking, and delivery management built with **ASP.NET Core 10** and **PostgreSQL**.

[![.NET](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![PostgreSQL](https://img.shields.io/badge/PostgreSQL-17-336791?logo=postgresql)](https://www.postgresql.org/)
[![Docker](https://img.shields.io/badge/Docker-Compose-2496ED?logo=docker)](https://www.docker.com/)
[![License](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)

## 🌟 Features

### Core Functionality
- **Parcel Registration** - Create parcels with addresses, weight, dimensions, and content items
- **Real-time Tracking** - Track parcels through their complete lifecycle with detailed events
- **Address Management** - Full CRUD operations for shipping and recipient addresses
- **Delivery Confirmation** - Capture proof of delivery with signatures and timestamps
- **Exception Handling** - Report and retry failed deliveries with automatic retry logic
- **Delivery Estimation** - Calculate time-sensitive delivery windows with timezone support

### Advanced Features
- **Cursor-based Pagination** - Efficient search with filters (status, service type, dates, keywords)
- **Analytics Dashboard** - Parcel counts by status, service breakdown, delivery performance, exception tracking
- **Parcel Watchers** - Subscribe to parcel updates via email notifications
- **Time-sensitive Delivery** - Support for guaranteed delivery times with timezone resolution
- **Content Items** - Track customs information with HS codes for international shipments
- **Partial Updates** - JSON Patch support for flexible parcel modifications

### Technical Highlights
- **Clean Architecture** - Domain-driven design with clear separation of concerns
- **API Versioning** - URL-based versioning with backward compatibility
- **Authentication** - API key-based authentication with role separation
- **Response Caching** - Optimized performance for analytics and search endpoints
- **Rate Limiting** - Protection against abuse with configurable limits
- **Health Checks** - Database and application health monitoring
- **OpenAPI/Swagger** - Interactive API documentation with Scalar UI
- **Entity Framework Core** - Code-first migrations with PostgreSQL
- **Integration Tests** - 174 tests covering all endpoints

## 🚀 Quick Start

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/)
- [Git](https://git-scm.com/)

### 1. Clone the Repository

```bash
git clone https://github.com/YOUR_USERNAME/ParcelTracking.git
cd ParcelTracking
```

### 2. Start Databases with Docker Compose

```bash
# Start both dev and test PostgreSQL containers
docker-compose up -d

# Verify containers are healthy
docker-compose ps
```

### 3. Apply Database Migrations

```bash
dotnet ef database update --project src/ParcelTracking.Infrastructure --startup-project src/ParcelTracking.Api
```

### 4. Seed Development Database

```bash
dotnet run --project src/ParcelTracking.Api -- --seed
```

This creates:
- 50 addresses
- 200 parcels with realistic data (Dec 2025 - Jan 2026)
- 730 tracking events
- 408 content items
- 27 delivery confirmations
- 30 parcel watchers

### 5. Run the API

```bash
dotnet run --project src/ParcelTracking.Api
```

The API will be available at:
- **HTTPS**: `https://localhost:7001`
- **HTTP**: `http://localhost:5000`
- **API Docs**: `https://localhost:7001/scalar/v1`

### 6. Test the API

```bash
# Run all tests (unit + integration)
dotnet test

# Run integration tests only
dotnet test tests/ParcelTracking.IntegrationTests

# Run unit tests only
dotnet test tests/ParcelTracking.UnitTests
```

## 📚 API Documentation

### Authentication

All endpoints (except public tracking) require API key authentication:

```bash
curl -H "X-Api-Key: dev-test-key-12345" https://localhost:7001/api/v1/parcels
```

### Key Endpoints

| Endpoint | Method | Description |
|----------|--------|-------------|
| `/api/v1/parcels` | GET | Search parcels with filters & pagination |
| `/api/v1/parcels` | POST | Register new parcel |
| `/api/v1/parcels/{id}` | GET | Get parcel details |
| `/api/v1/parcels/{id}` | PATCH | Partial update (JSON Patch) |
| `/api/v1/parcels/{id}/exception` | POST | Report delivery exception |
| `/api/v1/parcels/{id}/retry` | POST | Retry failed delivery |
| `/api/v1/parcels/{trackingNumber}/delivery-confirmation` | POST | Confirm delivery |
| `/api/v1/tracking/{trackingNumber}` | GET | Public tracking (no auth) |
| `/api/v1/tracking-events` | GET | List all tracking events |
| `/api/v1/addresses` | GET, POST | Manage addresses |
| `/api/v1/analytics/*` | GET | Various analytics endpoints |

### Example: Create a Parcel

```bash
curl -X POST https://localhost:7001/api/v1/parcels \
  -H "X-Api-Key: dev-test-key-12345" \
  -H "Content-Type: application/json" \
  -d '{
    "shipperAddressId": 1,
    "recipientAddressId": 2,
    "serviceType": "Express",
    "weight": 2.5,
    "weightUnit": "Lb",
    "description": "Laptop computer",
    "contentItems": [{
      "hsCode": "8471.30",
      "description": "Laptop computer",
      "quantity": 1,
      "unitValue": 1200.00,
      "currency": "USD",
      "weight": 2.5,
      "weightUnit": "Lb",
      "countryOfOrigin": "US"
    }]
  }'
```

### Example: Track a Parcel (Public)

```bash
curl https://localhost:7001/api/v1/tracking/PKTDJYJ6AIA8EBH
```

## 🏗️ Project Structure

```
ParcelTracking/
├── src/
│   ├── ParcelTracking.Api/              # API layer (controllers, middleware, auth)
│   ├── ParcelTracking.Application/      # Business logic & DTOs
│   │   ├── Services/                    # Service implementations
│   │   ├── DTOs/                        # Data transfer objects
│   │   ├── Data/                        # DbContext abstraction
│   │   ├── Helpers/                     # Utilities & calculations
│   │   └── Validation/                  # Custom validation attributes
│   ├── ParcelTracking.Domain/           # Domain entities & rules
│   │   ├── Entities/                    # Domain models
│   │   ├── Enums/                       # Domain enumerations
│   │   ├── Rules/                       # Business rules
│   │   └── Exceptions/                  # Domain exceptions
│   └── ParcelTracking.Infrastructure/   # Data access & external services
│       ├── Data/                        # EF Core context & configurations
│       │   └── Configurations/          # Entity configurations
│       ├── Migrations/                  # Database migrations
│       └── Services/                    # Infrastructure services
├── tests/
│   ├── ParcelTracking.IntegrationTests/ # API integration tests
│   └── ParcelTracking.UnitTests/        # Unit tests
├── docker-compose.yml                   # PostgreSQL dev & test databases
└── DOCKER-SETUP.md                      # Docker usage guide

```

## 🗄️ Database Schema

### Core Tables
- **Parcels** - Main parcel entity with status, service type, dimensions, weight
- **Addresses** - Shipping and recipient addresses
- **TrackingEvents** - Complete audit trail of parcel movements
- **ParcelContentItems** - Customs information for shipment contents
- **DeliveryConfirmations** - Proof of delivery with signatures
- **ParcelWatchers** - Email notification subscribers
- **ParcelParcelWatcher** - Many-to-many join table

### Key Relationships
- Parcel → ShipperAddress (1:1)
- Parcel → RecipientAddress (1:1)
- Parcel → ContentItems (1:N)
- Parcel → TrackingEvents (1:N)
- Parcel → DeliveryConfirmation (1:1)
- Parcel ↔ ParcelWatchers (N:N)

## 🐳 Docker Compose Setup

Two PostgreSQL containers managed with Docker Compose:

- **Dev Database** (`postgres-dev`):
  - Port: 5433
  - Data: Persistent (survives restarts)
  - Purpose: Development & manual testing

- **Test Database** (`postgres-test`):
  - Port: 5434
  - Data: Ephemeral (cleared on stop)
  - Purpose: Integration tests

See [DOCKER-SETUP.md](DOCKER-SETUP.md) for detailed usage.

## 🧪 Testing

### Test Coverage
- **174 integration tests** - Full API endpoint coverage
- **Unit tests** - Business logic and service layer
- **Test Database** - Isolated test environment with automatic cleanup

### Running Tests

```bash
# All tests
dotnet test

# With coverage
dotnet test --collect:"XPlat Code Coverage"

# Specific test class
dotnet test --filter "FullyQualifiedName~ParcelSearchEndpointsTests"

# Run in watch mode
dotnet watch test --project tests/ParcelTracking.IntegrationTests
```

## 🔧 Configuration

### appsettings.Development.json

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5433;Database=parceltracking;Username=parcel;Password=parcel123"
  },
  "Authentication": {
    "ApiKey": "dev-test-key-12345"
  }
}
```

### Environment Variables (Optional)

Create a `.env` file for custom configuration:

```env
POSTGRES_USER=parcel
POSTGRES_PASSWORD=parcel123
POSTGRES_DEV_DB=parceltracking
POSTGRES_TEST_DB=parceltracking_test
```

## 🚢 Deployment

### Production Considerations

1. **Change API Keys** - Replace development keys with secure secrets
2. **Enable HTTPS** - Configure TLS certificates
3. **Rate Limiting** - Enabled by default in production
4. **CORS** - Configure allowed origins
5. **Database** - Use managed PostgreSQL service (Azure, AWS RDS)
6. **Logging** - Integrate with Serilog or Application Insights
7. **Health Checks** - Monitor at `/health/ready` and `/health/live`

### Docker Production Build

```bash
# Build production image
docker build -t parceltracking-api -f src/ParcelTracking.Api/Dockerfile .

# Run with production settings
docker run -p 8080:8080 \
  -e ASPNETCORE_ENVIRONMENT=Production \
  -e ConnectionStrings__DefaultConnection="your-prod-connection-string" \
  parceltracking-api
```

## 📈 Performance

- **Response Caching** - 30s for search, 5min for analytics
- **Database Indexing** - Optimized queries on tracking numbers, status, dates
- **Cursor Pagination** - Efficient large dataset handling
- **Query Optimization** - Strategic use of `Include()` for eager loading

## 🔐 Security Features

- API Key Authentication
- Input Validation (FluentValidation-style attributes)
- SQL Injection Protection (parameterized queries)
- Rate Limiting (100 requests/min per IP)
- CORS Configuration
- Secure Password Storage (not exposed in repo)

## 🤝 Contributing

Contributions are welcome! Please follow these steps:

1. Fork the repository
2. Create a feature branch (`git checkout -b feature/AmazingFeature`)
3. Commit your changes (`git commit -m 'Add some AmazingFeature'`)
4. Push to the branch (`git push origin feature/AmazingFeature`)
5. Open a Pull Request

### Coding Standards
- Follow Clean Architecture principles
- Write integration tests for new endpoints
- Use meaningful commit messages
- Update documentation for API changes

## 📝 License

This project is licensed under the MIT License - see the [LICENSE](LICENSE) file for details.

## 🙏 Acknowledgments

- Built with [ASP.NET Core 10](https://docs.microsoft.com/en-us/aspnet/core/)
- Database: [PostgreSQL 17](https://www.postgresql.org/)
- ORM: [Entity Framework Core 10](https://docs.microsoft.com/en-us/ef/core/)
- API Docs: [Scalar](https://github.com/ScalarHQ/scalar)
- Testing: [xUnit](https://xunit.net/)
- Data Generation: [Bogus](https://github.com/bchavez/Bogus)

## 📧 Contact

For questions or support, please open an issue on GitHub.

---

**Happy Tracking! 📦✨**
