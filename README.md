# EShopMicroservices

**UDEMY COURSE WITH DISCOUNTED - Step by Step Development of this Repository -> https://www.udemy.com/course/microservices-architecture-and-implementation-on-dotnet/?couponCode=MARC24**

See the overall picture of **implementations on microservices with .net tools** on real-world **e-commerce microservices** project;

![microservices](https://github.com/aspnetrun/run-aspnetcore-microservices/assets/1147445/efe5e688-67f2-4ddd-af37-d9d3658aede4)

There is a couple of microservices which implemented **e-commerce** modules over **Catalog, Basket, Discount** and **Ordering** microservices with **NoSQL (DocumentDb, Redis)** and **Relational databases (PostgreSQL, Sql Server)** with communicating over **RabbitMQ Event Driven Communication** and using **Yarp API Gateway**.

## Develop in VS Code

You can work on this solution in VS Code without installing full Visual Studio.

### Prerequisites

- .NET 8 SDK
- Docker Desktop
- VS Code extensions recommended by this workspace, especially C# Dev Kit and Docker

### Open the workspace

```powershell
code EShopMicroservices.code-workspace
```

If the `code` command is not available, open VS Code and choose **File > Open Workspace from File...**, then select `EShopMicroservices.code-workspace`.

### Build

Use **Terminal > Run Build Task...** in VS Code, or run:

```powershell
dotnet restore src\eshop-microservices.vscode.sln -m:1
dotnet build src\eshop-microservices.vscode.sln --configuration Debug -m:1 --no-restore
```

The `-m:1` flag is intentional for this solution because it avoids silent solution-level MSBuild failures seen with parallel restore/build on this machine.

### Debug locally

1. Open the Run and Debug panel.
2. Select **Debug APIs + Gateway + Web**.
3. Press **F5**.

That compound launch starts the infrastructure containers with Docker Compose, builds the solution, then launches the Catalog, Basket, Discount gRPC, Ordering, YARP gateway, and Shopping web projects as local .NET processes.

Local ports used by the VS Code launch setup:

- Catalog.API: `http://localhost:6000`
- Basket.API: `http://localhost:6001`
- Discount.Grpc: `http://localhost:6002`
- Ordering.API: `http://localhost:6003`
- YarpApiGateway: `http://localhost:6004`
- Shopping.Web: `http://localhost:6005`

To stop infrastructure containers, run the VS Code task **docker compose: down**.

### Check Explanation of this Repository on Medium
* [.NET 8 Microservices: DDD, CQRS, Vertical/Clean Architecture and Event-Driven Communication](https://medium.com/@mehmetozkaya/net-8-microservices-ddd-cqrs-vertical-clean-architecture-2dd7ebaaf4bd)
