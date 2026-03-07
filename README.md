# OrderFlow - E-Commerce Order Management System

OrderFlow is a production-grade e-commerce backend built with **microservices architecture** using **.NET 10**, exposed through a **React 19** API explorer dashboard, and fully orchestrated with **.NET Aspire** and **Docker**.

## Table of Contents

- [General Architecture](#general-architecture)
- [Project Structure](#project-structure)
- [Microservices](#microservices)
- [Communication Patterns](#communication-patterns)
- [Business Workflows](#business-workflows)
- [API Gateway](#api-gateway)
- [Frontend Dashboard](#frontend-dashboard)
- [Infrastructure](#infrastructure)
- [Containerization](#containerization)
- [CI/CD Pipelines](#cicd-pipelines)
- [Observability](#observability)
- [Installation and Execution](#installation-and-execution)
- [Testing](#testing)
- [Technology Stack](#technology-stack)

---

## General Architecture

OrderFlow implements a **decoupled microservices architecture** with the **Database-per-Service** pattern. Each service has its own PostgreSQL database, ensuring complete data isolation.

```
┌─────────────────────────────────────────────────────────────────┐
│                  FRONTEND DASHBOARD (React 19)                  │
│               Interactive API Explorer & Sandbox                │
└────────────────────────┬────────────────────────────────────────┘
                         │
                         │ HTTP/JSON + JWT Auth
                         ▼
┌─────────────────────────────────────────────────────────────────┐
│               API GATEWAY (YARP) - Port 5000                    │
│  ┌─────────────┐ ┌──────────────┐ ┌────────────────────────┐   │
│  │Rate Limiting│ │JWT Validation│ │ Service Discovery      │   │
│  │   (Redis)   │ │ Centralized  │ │ (.NET Aspire)          │   │
│  └─────────────┘ └──────────────┘ └────────────────────────┘   │
└────────┬────────────────────┬────────────────────┬──────────────┘
         │                    │                    │
    ┌────▼────┐         ┌─────▼─────┐        ┌────▼─────┐
    │Identity │         │ Catalog   │        │ Orders   │
    │ :5001   │         │  :5002    │        │  :5003   │
    │         │◄───────►│           │◄──────►│          │
    └────┬────┘  HTTP   └─────┬─────┘  HTTP  └────┬─────┘
         │                    │                    │
    ┌────▼────┐         ┌─────▼─────┐        ┌────▼─────┐
    │identitydb│        │ catalogdb │        │ ordersdb │
    └─────────┘         └───────────┘        └──────────┘
         │                    │                    │
         └────────────────────┼────────────────────┘
                              │
                         PostgreSQL 16
                              │
              ┌───────────────┴───────────────┐
              │                               │
         ┌────▼────┐                    ┌─────▼──────┐
         │RabbitMQ │  ────────────────► │Notifications│
         │ Events  │                    │   Worker   │
         └─────────┘                    └────────────┘
                                              │
                                         ┌────▼────┐
                                         │  SMTP   │
                                         │(MailDev)│
                                         └─────────┘
```

### Design Principles

- **Database-per-Service**: Each microservice has its own PostgreSQL database
- **Event-Driven Architecture**: Asynchronous communication via RabbitMQ for non-critical operations
- **API Gateway Pattern**: Single entry point with centralized authentication
- **Service Discovery**: Automatic service discovery with .NET Aspire
- **Observability-First**: Integrated OpenTelemetry for traces, metrics, and logs

---

## Project Structure

```
Orderflow_Project_2025/
│
├── Orderflow.AppHost/               # .NET Aspire Orchestration
│   └── AppHost.cs                   # Services and infrastructure configuration
│
├── Orderflow.ServiceDefaults/       # Shared service configuration
│   └── Extensions.cs                # OpenTelemetry, Health Checks, etc.
│
├── Orderflow.Shared/                # Shared code between services
│   ├── DTOs/                        # Data Transfer Objects
│   ├── Events/                      # Integration Events (RabbitMQ)
│   │   ├── UserRegisteredEvent.cs
│   │   ├── OrderCreatedEvent.cs
│   │   └── OrderCancelledEvent.cs
│   └── Extensions/                  # Shared extensions
│
├── Orderflow.API.Gateway/           # API Gateway (YARP Reverse Proxy)
│   ├── Program.cs                   # Gateway configuration
│   └── appsettings.json             # YARP routes and clusters
│
├── Orderflow.Identity/              # Authentication Microservice
│   ├── Controllers/                 # AuthController, UsersController
│   ├── Services/                    # AuthService, UserService, TokenService
│   ├── Data/                        # IdentityDbContext, Migrations
│   └── Dockerfile
│
├── Orderflow.Catalog/               # Catalog Microservice
│   ├── Controllers/                 # ProductsController, CategoriesController
│   ├── Services/                    # ProductService, CategoryService, StockService
│   ├── Data/                        # CatalogDbContext, Entities
│   └── Dockerfile
│
├── Orderflow.Orders/                # Orders Microservice
│   ├── Controllers/                 # OrdersController, AdminOrdersController
│   ├── Services/                    # OrderService
│   ├── Clients/                     # CatalogClient (HTTP client)
│   ├── Data/                        # OrdersDbContext, Entities
│   └── Dockerfile
│
├── Orderflow.Notifications/         # Notifications Worker Service
│   ├── Consumers/                   # MassTransit Consumers
│   │   ├── UserRegisteredConsumer.cs
│   │   ├── OrderCreatedConsumer.cs
│   │   └── OrderCancelledConsumer.cs
│   ├── Services/                    # EmailService
│   └── Dockerfile
│
├── Orderflow.Web/                   # React 19 Frontend Dashboard
│   ├── src/                         # Source code
│   ├── Dockerfile                   # Multi-stage nginx build
│   └── nginx.conf                   # Production nginx config
│
├── Orderflow.Api.Identity.Test/     # Identity Unit Tests (NUnit)
├── Orderflow.Api.Catalog.Test/      # Catalog Unit Tests (NUnit + InMemory EF)
├── Orderflow.Api.Orders.Test/       # Orders Unit Tests (NUnit + InMemory EF + Moq)
├── TestOrderflow.Console/           # Integration Tests
│
├── .github/workflows/               # CI/CD Pipelines
│   ├── identity-api-workflow.yml
│   ├── catalog-api-workflow.yml
│   ├── orders-api-workflow.yml
│   ├── notifications-worker-workflow.yml
│   ├── gateway-api-workflow.yml
│   └── frontend-workflow.yml
│
├── scripts/
│   └── init-databases.sql           # PostgreSQL multi-database init script
│
├── docker-compose.yaml              # Full stack containerization
├── .env.example                     # Environment variable template
├── .dockerignore                    # Docker build exclusions
├── Directory.Packages.props         # Centralized NuGet version management
└── ProyectoOrderflow.sln            # .NET Solution
```

---

## Microservices

### 1. Orderflow.Identity (Port 5001)

**Responsibility**: Authentication, authorization, and user management.

| Feature | Description |
|---------|-------------|
| JWT Authentication | Token generation and validation |
| ASP.NET Core Identity | User and role management |
| User CRUD | Administrative operations |
| Role Management | Admin, Customer |
| Account Locking | Security and access control |

**Main Endpoints:**
```
POST   /api/v1/auth/register           # Public registration
POST   /api/v1/auth/login              # Login → JWT Token
GET    /api/v1/users/me                # User profile (auth)
PUT    /api/v1/users/me                # Update profile (auth)
GET    /api/v1/admin/users             # List users (admin)
POST   /api/v1/admin/users/{id}/lock   # Lock user (admin)
```

**Database**: `identitydb`

---

### 2. Orderflow.Catalog (Port 5002)

**Responsibility**: Product, category, and inventory management.

| Feature | Description |
|---------|-------------|
| Product CRUD | Complete product management |
| Categories | Catalog organization |
| Stock Control | Real-time availability |
| Inventory Reservation | For order processing |

**Data Model:**
```
Category (1) ──── (N) Product (1) ──── (1) Stock
    │                     │                  │
    ├─ Id                 ├─ Id              ├─ QuantityAvailable
    ├─ Name               ├─ Name            ├─ QuantityReserved
    └─ Description        ├─ Price           └─ UpdatedAt
                          ├─ IsActive
                          └─ CategoryId
```

**Main Endpoints:**
```
GET    /api/v1/categories                    # List categories
GET    /api/v1/products                      # List products (paginated)
GET    /api/v1/products/{id}                 # Product details
POST   /api/v1/products/{id}/stock/reserve   # Reserve stock (internal)
POST   /api/v1/products/{id}/stock/release   # Release stock (internal)
```

**Database**: `catalogdb`

---

### 3. Orderflow.Orders (Port 5003)

**Responsibility**: Complete order lifecycle management.

| Feature | Description |
|---------|-------------|
| Order Creation | With stock validation |
| Order States | Controlled transitions |
| Cancellation | Automatic stock release |
| History | By user and administrator |

**Order States:**
```
Pending → Confirmed → Processing → Shipped → Delivered
   ↓           ↓
Cancelled  Cancelled
```

**Main Endpoints:**
```
POST   /api/v1/orders                        # Create order (auth)
GET    /api/v1/orders                        # My orders (auth)
GET    /api/v1/orders/{id}                   # Order details (auth)
POST   /api/v1/orders/{id}/cancel            # Cancel order (auth)
GET    /api/v1/admin/orders                  # All orders (admin)
PATCH  /api/v1/admin/orders/{id}/status      # Change status (admin)
```

**Database**: `ordersdb`

---

### 4. Orderflow.Notifications (Worker Service)

**Responsibility**: Asynchronous email notification processing.

| Feature | Description |
|---------|-------------|
| RabbitMQ Consumer | Listens to events with MassTransit |
| Email Sending | Via MailKit/SMTP |
| Automatic Retries | Policy: 1s, 5s, 15s, 30s |

**Processed Events:**
```
UserRegisteredEvent   → Welcome email
OrderCreatedEvent     → Order confirmation
OrderCancelledEvent   → Cancellation notification
```

**Does not expose HTTP endpoints** (it's a background worker)

---

## Communication Patterns

### Synchronous Communication (HTTP/REST)

Used for operations requiring immediate response and real-time validation.

```
┌──────────────┐          HTTP Request           ┌───────────────┐
│    Orders    │ ───────────────────────────────►│    Catalog    │
│   Service    │◄─────────────────────────────── │    Service    │
└──────────────┘          HTTP Response          └───────────────┘
```

**Use Cases:**
- Validate product existence
- Verify stock availability
- Reserve inventory for an order
- Release stock on cancellation

---

### Asynchronous Communication (RabbitMQ + MassTransit)

Used for decoupled operations, notifications, and background processing.

```
┌──────────────┐     Publish Event      ┌───────────┐     Consume      ┌───────────────┐
│   Identity   │ ──────────────────────►│           │─────────────────►│               │
│   Orders     │                        │ RabbitMQ  │                  │ Notifications │
│   Service    │                        │           │                  │    Worker     │
└──────────────┘                        └───────────┘                  └───────────────┘
```

**Integration Events:**
```csharp
// Orderflow.Shared/Events/
public record UserRegisteredEvent(string UserId, string Email, string FirstName);
public record OrderCreatedEvent(int OrderId, string UserId, IEnumerable<OrderItemEvent> Items);
public record OrderCancelledEvent(int OrderId, string UserId, IEnumerable<OrderItemEvent> Items);
```

---

## Business Workflows

### 1. User Registration

```
Client → POST /api/v1/auth/register → API Gateway → Identity Service
                                                          │
                              ┌───────────────────────────┼────────────────────┐
                              ▼                           ▼                    ▼
                       Create in identitydb        Generate JWT Token   Publish UserRegisteredEvent
                                                                               │
                                                                               ▼
                                                                     Notifications Worker
                                                                               │
                                                                               ▼
                                                                         Welcome Email
```

### 2. Order Creation (Complete Workflow)

```
Client → POST /api/v1/orders + JWT → API Gateway (validates JWT + Rate Limit)
                                               │
                                               ▼
                                         Orders Service
                                               │
                      ┌────────────────────────┤
                      ▼                        ▼
              Validate Products    →    Catalog Service (HTTP)
                      │                        │
                      └────────────────────────┘
                                               │
                                               ▼
                                       Reserve Stock in catalogdb
                                               │
                              ┌────────────────┤
                              ▼                ▼
                       Create in ordersdb   Publish OrderCreatedEvent
                                                       │
                                                       ▼
                                             Notifications Worker
                                                       │
                                                       ▼
                                              Order Confirmation Email
```

### 3. Order Cancellation

```
POST /api/v1/orders/{id}/cancel
        │
        ▼
  Orders Service
  1. Validate order owner
  2. Validate cancellable status (Pending or Confirmed)
        │
        ▼
  Catalog Service (HTTP)
  3. Release reserved stock per item
        │
        ▼
  Orders Service
  4. Update status to "Cancelled"
  5. Publish OrderCancelledEvent
        │
        ▼
  Notifications Worker
  6. Send cancellation email
```

---

## API Gateway

The **API Gateway** is the single entry point for all client requests. Implemented with **YARP (Yet Another Reverse Proxy)**.

### Features

| Feature | Implementation |
|---------|----------------|
| Reverse Proxy | YARP 2.3.0 |
| Rate Limiting | Redis + Sliding Window |
| Authentication | Centralized JWT Bearer |
| Service Discovery | Automatic .NET Aspire |
| CORS | Configured for frontend |

### Authorization Policies

| Policy | Description | Routes |
|--------|-------------|--------|
| `anonymous` | No authentication | `/api/v1/auth/*`, `/api/v1/products/*`, `/api/v1/categories/*` |
| `authenticated` | Valid JWT required | `/api/v1/users/*`, `/api/v1/orders/*` |
| `admin` | JWT + Admin Role | `/api/v1/admin/*` |

### Route Configuration (YARP)

```yaml
# Identity Routes
/api/v1/auth/*              → Identity Service (anonymous)
/api/v1/users/*             → Identity Service (authenticated)
/api/v1/admin/users/*       → Identity Service (admin)

# Catalog Routes
/api/v1/categories/*        → Catalog Service (anonymous)
/api/v1/products/*          → Catalog Service (anonymous)

# Orders Routes
/api/v1/orders/*            → Orders Service (authenticated)
/api/v1/admin/orders/*      → Orders Service (admin)
```

---

## Frontend Dashboard

The frontend is a **React 19 Single Page Application** built as an interactive sandbox to explore and exercise all backend API capabilities in real time. It connects **exclusively** to the API Gateway—never directly to the microservices—making it the ideal tool for validating the full request lifecycle: authentication, authorization, rate limiting, and event-driven flows.

### What It Does

- **Live authentication**: register, login, and inspect JWT tokens
- **Product & category browsing**: real-time catalog with search and filters
- **Order management**: place orders, track status transitions, and trigger cancellations
- **Event observation**: watch notifications flow through RabbitMQ via MailDev

### Backend Connection

```
┌──────────────────────┐
│   Frontend Dashboard │
│       React 19       │
└──────────┬───────────┘
           │
           │  HTTP Requests (Axios)
           │  Authorization: Bearer <JWT>
           │
           ▼
┌──────────────────────┐
│     API Gateway      │
│   localhost:5000     │
│                      │
│  • Validates JWT     │
│  • Rate Limiting     │
│  • Routes request    │
│  • CORS enabled      │
└──────────────────────┘
```

### Connection Configuration

The frontend obtains the gateway URL automatically from **.NET Aspire** via environment variables:

```typescript
// config.ts - injected by Aspire or .env
const gatewayUrl = import.meta.env.VITE_API_GATEWAY_URL;
```

### Frontend Technology Stack

| Component | Technology | Version |
|-----------|------------|---------|
| Framework | React | 19.2.0 |
| Language | TypeScript | 5.9.3 |
| Build Tool | Vite (rolldown) | 6.3.5 |
| Routing | React Router | 7.10.1 |
| State/Cache | TanStack Query | 5.90.12 |
| HTTP Client | Axios | 1.13.2 |
| Styles | Tailwind CSS | 3.4.17 |

---

## Infrastructure

### .NET Aspire (Recommended for Development)

Aspire automatically orchestrates all infrastructure:

```csharp
// AppHost.cs
var postgres = builder.AddPostgres("postgres")
    .WithDataVolume("orderflow-postgres-data-v2")
    .WithPgAdmin();

var identityDb = postgres.AddDatabase("identitydb");
var catalogDb  = postgres.AddDatabase("catalogdb");
var ordersDb   = postgres.AddDatabase("ordersdb");

var redis    = builder.AddRedis("cache");
var rabbitmq = builder.AddRabbitMQ("messaging").WithManagementPlugin();
var maildev  = builder.AddContainer("maildev", "maildev/maildev");
```

---

## Containerization

Every service has a dedicated **multi-stage Dockerfile** using the official Microsoft .NET 10 images. A single `docker-compose.yaml` at the root orchestrates the full stack.

### Dockerfiles

| Service | Base Image | Port |
|---------|------------|------|
| `Orderflow.Identity` | `mcr.microsoft.com/dotnet/aspnet:10.0` | 8080 |
| `Orderflow.Catalog` | `mcr.microsoft.com/dotnet/aspnet:10.0` | 8080 |
| `Orderflow.Orders` | `mcr.microsoft.com/dotnet/aspnet:10.0` | 8080 |
| `Orderflow.Notifications` | `mcr.microsoft.com/dotnet/runtime:10.0` | — |
| `Orderflow.API.Gateway` | `mcr.microsoft.com/dotnet/aspnet:10.0` | 8080 |
| `Orderflow.Web` | `nginx:alpine` | 80 |

### Quick Start with Docker Compose

```bash
# 1. Copy and fill the environment file
cp .env.example .env
# Edit .env with your values (see .env.example for guidance)

# 2. Start the full stack
docker-compose up -d

# 3. Check status
docker-compose ps

# 4. View logs
docker-compose logs -f gateway
```

### Environment Variables

All sensitive configuration is managed through environment variables. See `.env.example` for a complete reference with documentation for each variable.

**Required variables:**

| Variable | Description |
|----------|-------------|
| `POSTGRES_USER` | PostgreSQL username |
| `POSTGRES_PASSWORD` | PostgreSQL password |
| `RABBITMQ_USER` | RabbitMQ username |
| `RABBITMQ_PASSWORD` | RabbitMQ password |
| `JWT_SECRET` | JWT signing key (minimum 32 characters) |

**Optional variables:**

| Variable | Description |
|----------|-------------|
| `GOOGLE_CLIENT_ID` | Google OAuth client ID |
| `GOOGLE_CLIENT_SECRET` | Google OAuth client secret |
| `FRONTEND_URL` | Frontend URL for OAuth redirects |

### Docker Compose Services

| Container | Image | Exposed Port |
|-----------|-------|-------------|
| `orderflow-postgres` | postgres:16 | 5432 |
| `orderflow-redis` | redis:7-alpine | 6379 |
| `orderflow-rabbitmq` | rabbitmq:3-management-alpine | 5672, 15672 |
| `orderflow-maildev` | maildev/maildev | 1080, 1025 |
| `orderflow-identity` | orderflow-identity:latest | 5001 |
| `orderflow-catalog` | orderflow-catalog:latest | 5002 |
| `orderflow-orders` | orderflow-orders:latest | 5003 |
| `orderflow-notifications` | orderflow-notifications:latest | — |
| `orderflow-gateway` | orderflow-gateway:latest | 5000 |

---

## CI/CD Pipelines

Each service has a dedicated GitHub Actions workflow that builds, tests, and pushes a Docker image to **GitHub Container Registry (ghcr.io)**.

### Workflows

| Workflow | Trigger Path | Docker Image |
|----------|-------------|-------------|
| `identity-api-workflow.yml` | `Orderflow.Identity/**` | `ghcr.io/.../orderflow-identity-api` |
| `catalog-api-workflow.yml` | `Orderflow.Catalog/**` | `ghcr.io/.../orderflow-catalog-api` |
| `orders-api-workflow.yml` | `Orderflow.Orders/**` | `ghcr.io/.../orderflow-orders-api` |
| `notifications-worker-workflow.yml` | `Orderflow.Notifications/**` | `ghcr.io/.../orderflow-notifications-worker` |
| `gateway-api-workflow.yml` | `Orderflow.API.Gateway/**` | `ghcr.io/.../orderflow-api-gateway` |
| `frontend-workflow.yml` | `Orderflow.Web/**` | `ghcr.io/.../orderflow-web` |

### Pipeline Stages

```
Push to main/develop
        │
        ▼
┌───────────────┐
│  Build & Test │  ← Restores, builds, runs NUnit tests, uploads coverage
└───────┬───────┘
        │ (on success)
        ▼
┌───────────────┐
│ Docker Build  │  ← Multi-stage build, layer cache via GitHub Actions
│   & Push      │  ← Pushes to ghcr.io (skipped on PRs)
└───────────────┘
```

### Docker Image Tags

| Trigger | Tag |
|---------|-----|
| Push to `main` | `latest` + commit SHA |
| Push to `develop` | `develop` + commit SHA |
| Pull Request | Build only (no push) |

---

## Observability

The project implements **OpenTelemetry** for complete observability.

### Components

| Type | Technology | Description |
|------|------------|-------------|
| Traces | OpenTelemetry | Distributed request tracking |
| Metrics | OpenTelemetry | Counters, latencies, errors |
| Logs | Serilog | Structured logging with correlation |
| Dashboard | .NET Aspire | Integrated visualization |

### Aspire Dashboard

Available at: `https://localhost:17225`

Provides:
- Real-time status of all services
- Aggregated logs with search
- Distributed traces between services
- Performance metrics
- Health checks

### Health Checks

Each service exposes health endpoints:
```
GET /health       # General status
GET /alive        # Liveness probe
GET /ready        # Readiness probe
```

---

## Installation and Execution

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Docker Desktop](https://www.docker.com/products/docker-desktop)
- [Node.js 22+](https://nodejs.org/) (for the frontend)

### Option 1: Docker Compose (Full Stack)

```bash
cp .env.example .env
# Edit .env with your secrets

docker-compose up -d
```

| Service | URL |
|---------|-----|
| API Gateway | http://localhost:5000 |
| Frontend Dashboard | http://localhost:5173 |
| RabbitMQ Management | http://localhost:15672 |
| MailDev (emails) | http://localhost:1080 |
| PostgreSQL | localhost:5432 |

### Option 2: .NET Aspire (Recommended for Development)

```bash
git clone <repository-url>
cd Orderflow_Project_2025

dotnet run --project Orderflow.AppHost
```

**Aspire Dashboard**: https://localhost:17225

### Option 3: Manual Execution

```bash
# 1. Start infrastructure
docker-compose up -d postgres redis rabbitmq maildev

# 2. Run each service (in separate terminals)
dotnet run --project Orderflow.Identity
dotnet run --project Orderflow.Catalog
dotnet run --project Orderflow.Orders
dotnet run --project Orderflow.Notifications
dotnet run --project Orderflow.API.Gateway

# 3. Run frontend
cd Orderflow.Web
npm install
npm run dev
```

### API Documentation (Scalar)

| Service | URL |
|---------|-----|
| API Gateway | http://localhost:5000/scalar/v1 |
| Identity | http://localhost:5001/scalar/v1 |
| Catalog | http://localhost:5002/scalar/v1 |
| Orders | http://localhost:5003/scalar/v1 |

---

## Testing

### Test Projects

| Project | Service | Strategy | Coverage |
|---------|---------|----------|----------|
| `Orderflow.Api.Identity.Test` | Identity | Moq + MockQueryable | AuthService, UserService, RoleService |
| `Orderflow.Api.Catalog.Test` | Catalog | InMemory EF Core | CategoryService, ProductService, StockService |
| `Orderflow.Api.Orders.Test` | Orders | InMemory EF + Moq HttpClient + Moq MassTransit | OrderService (CRUD, state machine, events) |

### Testing Stack

| Component | Technology | Version |
|-----------|------------|---------|
| Framework | NUnit | 4.2.2 |
| Mocking | Moq | 4.20.72 |
| LINQ Mocking | MockQueryable | 10.0.1 |
| InMemory DB | EF Core InMemory | 10.0.0 |
| Code Coverage | coverlet.collector | 6.0.2 |

### Run Tests

```bash
# Run all tests
dotnet test

# With code coverage report
dotnet test --collect:"XPlat Code Coverage"

# Specific project
dotnet test Orderflow.Api.Identity.Test
dotnet test Orderflow.Api.Catalog.Test
dotnet test Orderflow.Api.Orders.Test

# Verbose output
dotnet test --verbosity normal
```

### Mock Patterns Used

**Identity tests** use `Moq` to mock ASP.NET Core Identity infrastructure (UserManager, SignInManager) and MassTransit's `IPublishEndpoint`:

```csharp
var userStoreMock = new Mock<IUserStore<IdentityUser>>();
_userManagerMock = new Mock<UserManager<IdentityUser>>(userStoreMock.Object, ...);
_publishEndpointMock = new Mock<IPublishEndpoint>();
```

**Catalog tests** use EF Core InMemory database—no mocks needed, services are tested against a real in-memory store:

```csharp
var options = new DbContextOptionsBuilder<CatalogDbContext>()
    .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
    .Options;
_db = new CatalogDbContext(options);
_sut = new CategoryService(_db);
```

**Orders tests** combine InMemory EF with `Moq` for the HTTP client (catalog calls) and MassTransit:

```csharp
var handlerMock = new Mock<HttpMessageHandler>();
handlerMock.Protected()
    .SetupSequence<Task<HttpResponseMessage>>("SendAsync", ...)
    .ReturnsAsync(/* product response */)
    .ReturnsAsync(/* stock reserve response */);
```

---

## Technology Stack

### Backend

| Component | Technology | Version |
|-----------|------------|---------|
| Framework | .NET | 10.0 |
| Web Framework | ASP.NET Core | 10.0 |
| ORM | Entity Framework Core | 10.0 |
| Database | PostgreSQL | 16 |
| Message Broker | RabbitMQ | 3 |
| Messaging | MassTransit | 8.4.0 |
| Cache | Redis | 7 |
| API Gateway | YARP | 2.3.0 |
| Rate Limiting | RedisRateLimiting | 1.2.0 |
| Authentication | JWT Bearer + Identity | 10.0 |
| Validation | FluentValidation | 12.1.0 |
| Email | MailKit | 4.12.1 |
| API Docs | Scalar / OpenAPI | Latest |
| Observability | OpenTelemetry | 1.14.0 |
| Orchestration | .NET Aspire | 13.0.0 |

### DevOps

| Component | Technology |
|-----------|------------|
| Containerization | Docker + Docker Compose |
| CI/CD | GitHub Actions |
| Registry | GitHub Container Registry (ghcr.io) |
| Orchestration (dev) | .NET Aspire |

### Development Credentials

| Field | Value |
|-------|-------|
| Email | admin@admin.com |
| Password | Test12345. |
| Role | Admin |

---

## Project Status

### Backend

- [x] Identity Microservice (JWT, Google OAuth, Roles, User CRUD)
- [x] Catalog Microservice (Products, Categories, Stock with reservation)
- [x] Orders Microservice (Lifecycle, State Machine, Cancellation)
- [x] Notifications Worker (RabbitMQ consumers, Emails)
- [x] API Gateway (YARP, Rate Limiting, Centralized JWT)
- [x] RabbitMQ / MassTransit integration
- [x] PostgreSQL with migrations (per-service databases)
- [x] OpenTelemetry (traces, metrics, logs)
- [x] Unit tests (Identity, Catalog, Orders)

### Infrastructure & DevOps

- [x] Dockerfiles for all services (.NET 10 multi-stage)
- [x] docker-compose.yaml (full stack)
- [x] .env.example (documented, no secrets committed)
- [x] GitHub Actions CI/CD pipelines (per service)
- [x] Docker image publishing to ghcr.io

### Frontend

- [x] React 19 SPA with TypeScript
- [x] TanStack Query state management
- [x] JWT authentication flow
- [x] API Gateway integration
- [x] Dockerfile (nginx production build)

---

## License

This project is under the MIT license.

---

## Contributing

1. Fork the repository
2. Create a branch (`git checkout -b feature/new-feature`)
3. Commit your changes (`git commit -m 'feat: new feature'`)
4. Push to the branch (`git push origin feature/new-feature`)
5. Open a Pull Request
