# Docker Compose Setup

This project uses Docker Compose to manage PostgreSQL databases for development and testing.

## Quick Start

### Start both databases
```bash
docker-compose up -d
```

### Check container status
```bash
docker-compose ps
```

### View logs
```bash
# All containers
docker-compose logs -f

# Specific container
docker-compose logs -f postgres-dev
docker-compose logs -f postgres-test
```

### Stop containers
```bash
docker-compose down
```

### Stop and remove volumes (clean slate for dev database)
```bash
docker-compose down -v
```

## Database Configuration

### Development Database (postgres-dev)
- **Host:** localhost
- **Port:** 5433
- **Database:** parceltracking
- **Username:** parcel
- **Password:** parcel123
- **Data Persistence:** Yes (volume: postgres-dev-data)

### Test Database (postgres-test)
- **Host:** localhost
- **Port:** 5434
- **Database:** parceltracking_test
- **Username:** parcel
- **Password:** parcel123
- **Data Persistence:** No (ephemeral - data cleared on container stop)

## Connection Strings

### Development (appsettings.Development.json)
```json
"ConnectionStrings": {
  "DefaultConnection": "Host=localhost;Port=5433;Database=parceltracking;Username=parcel;Password=parcel123"
}
```

### Testing (CustomWebApplicationFactory.cs)
```csharp
private const string TestConnectionString = "Host=localhost;Port=5434;Database=parceltracking_test;Username=parcel;Password=parcel123";
```

## Useful Commands

### Access PostgreSQL CLI in dev container
```bash
docker exec -it parceltracking-dev-db psql -U parcel -d parceltracking
```

### Access PostgreSQL CLI in test container
```bash
docker exec -it parceltracking-test-db psql -U parcel -d parceltracking_test
```

### Check PostgreSQL version
```bash
docker exec -it parceltracking-dev-db psql --version
```

### Restart a specific container
```bash
docker-compose restart postgres-dev
docker-compose restart postgres-test
```

### View container health status
```bash
docker inspect parceltracking-dev-db --format='{{json .State.Health}}'
docker inspect parceltracking-test-db --format='{{json .State.Health}}'
```

## Troubleshooting

### Port already in use
If you get a port conflict error, another service might be using ports 5433 or 5434. You can:
1. Stop the conflicting service
2. Change the port mapping in `docker-compose.yml` (e.g., "5435:5432")
3. Update your connection strings accordingly

### Container won't start
```bash
# Check logs for errors
docker-compose logs postgres-dev
docker-compose logs postgres-test

# Remove containers and volumes, then start fresh
docker-compose down -v
docker-compose up -d
```

### Database connection refused
Wait for health checks to pass before connecting:
```bash
docker-compose ps
# Both containers should show "healthy" status
```

## Development Workflow

1. **Start databases:**
   ```bash
   docker-compose up -d
   ```

2. **Run migrations (first time or after pulling schema changes):**
   ```bash
   dotnet ef database update --project src/ParcelTracking.Infrastructure --startup-project src/ParcelTracking.Api
   ```

3. **Run the application:**
   ```bash
   dotnet run --project src/ParcelTracking.Api
   ```

4. **Run integration tests:**
   ```bash
   dotnet test tests/ParcelTracking.IntegrationTests
   ```

5. **Stop databases when done:**
   ```bash
   docker-compose down
   ```

## Notes

- The **dev database** uses persistent storage - your data survives container restarts
- The **test database** is ephemeral - data is cleared when you stop the container
- Both databases use health checks to ensure they're ready before accepting connections
- Both databases are on the same Docker network for potential future service integration
