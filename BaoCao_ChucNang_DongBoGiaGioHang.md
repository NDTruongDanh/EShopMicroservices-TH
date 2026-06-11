# Báo cáo chức năng mới: Đồng bộ giá giỏ hàng khi giá sản phẩm thay đổi

## 1. Chức năng đã triển khai

Chức năng mới được triển khai là **Đồng bộ giá giỏ hàng khi giá sản phẩm thay đổi** (Basket Price Synchronization) trong hệ thống EShopMicroservices.

Trước đây, khi quản trị viên cập nhật giá sản phẩm trong `Catalog Service`, các giỏ hàng đang chứa sản phẩm đó vẫn giữ **giá cũ** đã lưu tại thời điểm thêm vào giỏ. Người dùng chỉ thấy giá mới khi tự thêm lại sản phẩm. Với chức năng mới, khi giá sản phẩm thay đổi, `Catalog Service` phát ra integration event `ProductPriceChangedEvent` qua RabbitMQ, và `Basket Service` tự động cập nhật lại giá của sản phẩm đó trong **tất cả giỏ hàng** đang chứa nó, đồng thời làm mới cache Redis.

Chức năng này áp dụng các kiến trúc/kỹ thuật chính của project:

- **Microservices**: hai service độc lập (`Catalog` và `Basket`) phối hợp với nhau mà không gọi trực tiếp lẫn nhau.
- **Event-driven**: `Catalog Service` đóng vai trò **publisher**, `Basket Service` đóng vai trò **consumer** thông qua RabbitMQ và MassTransit.
- **Vertical Slice Architecture**: logic publish nằm ngay trong slice `UpdateProduct` của `Catalog.API`.
- **CQRS**: việc publish event được thực hiện trong `UpdateProductCommandHandler` sau khi command cập nhật sản phẩm thành công.
- **Decorator Pattern**: consumer trong `Basket.API` lưu giỏ hàng thông qua `IBasketRepository`, nhờ đó decorator `CachedBasketRepository` tự động cập nhật cả Redis cache.

Các file chính đã thêm/cập nhật:

- `src/BuildingBlocks/BuildingBlocks.Messaging/Events/ProductPriceChangedEvent.cs` (mới)
- `src/Services/Catalog/Catalog.API/Products/UpdateProduct/UpdateProductHandler.cs` (cập nhật)
- `src/Services/Catalog/Catalog.API/Program.cs` (cập nhật — đăng ký MassTransit/RabbitMQ)
- `src/Services/Catalog/Catalog.API/Catalog.API.csproj` (cập nhật — thêm reference đến `BuildingBlocks.Messaging`)
- `src/Services/Catalog/Catalog.API/appsettings.json` (cập nhật — thêm cấu hình `MessageBroker`)
- `src/Services/Basket/Basket.API/EventHandlers/ProductPriceChangedEventHandler.cs` (mới)
- `src/Services/Basket/Basket.API/Program.cs` (cập nhật — đăng ký consumer)
- `src/docker-compose.override.yml` (cập nhật — thêm biến môi trường `MessageBroker__*` cho `catalog.api`)

## 2. Mô tả ngắn luồng xử lý chức năng mới

Luồng xử lý đồng bộ giá giỏ hàng như sau:

1. Quản trị viên cập nhật sản phẩm bằng cách gửi request qua API Gateway:

```http
PUT /catalog-service/products
```

Body request:

```json
{
  "id": "c67d6323-e8b1-4bdf-9a75-b0d0d2e7e914",
  "name": "Samsung 10",
  "category": ["Smart Phone"],
  "description": "...",
  "imageFile": "product-2.png",
  "price": 999
}
```

2. API Gateway chuyển tiếp request đến `Catalog.API`.
3. Endpoint tạo `UpdateProductCommand` và gửi command qua MediatR.
4. `UpdateProductCommandValidator` kiểm tra dữ liệu đầu vào (Id, Name, Price > 0).
5. `UpdateProductCommandHandler` tải sản phẩm từ database (Marten/PostgreSQL) và **so sánh giá cũ với giá mới**.
6. Handler cập nhật sản phẩm và lưu vào database bằng `session.SaveChangesAsync()`.
7. Nếu giá **có thay đổi**, handler publish integration event qua `IPublishEndpoint` của MassTransit:

```csharp
var eventMessage = new ProductPriceChangedEvent
{
    ProductId = product.Id,
    ProductName = product.Name,
    NewPrice = product.Price
};

await publishEndpoint.Publish(eventMessage, cancellationToken);
```

8. Event được đẩy lên RabbitMQ. Nếu giá không đổi (chỉ sửa tên, mô tả...), **không có event nào được phát** để tránh xử lý thừa.
9. `ProductPriceChangedEventHandler` trong `Basket.API` (một MassTransit consumer) nhận event từ RabbitMQ.
10. Consumer dùng Marten LINQ query để tìm tất cả giỏ hàng đang chứa sản phẩm:

```csharp
var baskets = await session.Query<ShoppingCart>()
    .Where(basket => basket.Items.Any(item => item.ProductId == message.ProductId))
    .ToListAsync(context.CancellationToken);
```

11. Với mỗi giỏ hàng tìm được, consumer cập nhật `Price` của các item tương ứng theo giá mới.
12. Giỏ hàng được lưu lại qua `repository.StoreBasket(...)`. Vì `IBasketRepository` được decorate bởi `CachedBasketRepository`, thao tác này **vừa ghi vào PostgreSQL vừa làm mới Redis cache**.
13. Lần tiếp theo người dùng mở trang giỏ hàng trên `Shopping.Web`, giá hiển thị đã là giá mới mà không cần thao tác gì thêm.

Kết quả kiểm thử thực tế: cập nhật giá sản phẩm `Samsung 10` từ `840` lên `999`, sau vài giây giỏ hàng test tự động đổi giá item thành `999`, log của `Basket.API` ghi nhận:

```text
Integration Event handled: ProductPriceChangedEvent
Updated price of product c67d6323-... to 999 in 1 basket(s)
```

## 3. Vai trò của RabbitMQ, gRPC và API Gateway trong chức năng này

### 3.1. Vai trò của RabbitMQ

RabbitMQ là **công nghệ trung tâm** của chức năng này, được sử dụng ở cả hai phía publish và consume.

Đây là điểm khác biệt so với các chức năng trước: trước đây RabbitMQ chỉ có một luồng event duy nhất (`BasketCheckoutEvent` từ Basket sang Ordering, và `OrderCancelledIntegrationEvent` mới chỉ có publisher). Chức năng này bổ sung luồng event **hai chiều hoàn chỉnh** theo hướng ngược lại: từ `Catalog` sang `Basket`, có cả publisher lẫn consumer hoạt động thực tế.

Vai trò cụ thể của RabbitMQ:

- Là message broker trung gian truyền sự kiện thay đổi giá từ `Catalog Service` đến `Basket Service`.
- Giúp `Catalog Service` **không cần biết** sự tồn tại của `Basket Service`: Catalog chỉ publish event, không gọi API của Basket, không phụ thuộc vào địa chỉ hay tình trạng hoạt động của Basket.
- Đảm bảo tính bền vững: nếu `Basket Service` tạm thời không hoạt động, event vẫn nằm trong queue và được xử lý khi service khởi động lại.
- Cho phép mở rộng trong tương lai: các service khác có thể cùng subscribe event này, ví dụ Notification Service gửi email "sản phẩm trong giỏ hàng của bạn vừa giảm giá".

Luồng event-driven:

```text
UpdateProductCommandHandler (Catalog.API)
    -> Publish ProductPriceChangedEvent
        -> RabbitMQ (exchange/queue do MassTransit quản lý)
            -> ProductPriceChangedEventHandler (Basket.API)
                -> Cập nhật giỏ hàng trong PostgreSQL (Marten)
                -> Làm mới Redis cache (qua CachedBasketRepository)
```

Thư viện **MassTransit** được dùng làm lớp trừu tượng trên RabbitMQ (qua extension `AddMessageBroker` trong `BuildingBlocks.Messaging`): phía Catalog đăng ký `IPublishEndpoint` để publish, phía Basket đăng ký consumer bằng `AddMessageBroker(configuration, Assembly.GetExecutingAssembly())` — đúng theo cách `Ordering Service` đã đăng ký consumer trước đó.

### 3.2. Vai trò của API Gateway

API Gateway được sử dụng ở **điểm khởi đầu** của luồng.

Request cập nhật giá sản phẩm đi qua YARP API Gateway bằng route:

```http
PUT /catalog-service/products
```

Trong cấu hình YARP, route `/catalog-service/{**catch-all}` được map đến `catalog-cluster`. Gateway bỏ prefix `/catalog-service` và chuyển request đến `Catalog.API`.

Vai trò cụ thể của API Gateway trong chức năng này:

- Cung cấp điểm truy cập thống nhất cho client khi cập nhật sản phẩm.
- Ẩn địa chỉ nội bộ của `Catalog.API`.
- Áp dụng rate limiting đã cấu hình sẵn ở gateway.

Lưu ý: phần **lan truyền event** giữa hai service (Catalog → RabbitMQ → Basket) **không đi qua** API Gateway, vì đây là giao tiếp nội bộ bất đồng bộ giữa các service, không phải request từ client.

### 3.3. Vai trò của gRPC

gRPC **không được sử dụng trực tiếp** trong chức năng đồng bộ giá.

Trong project, gRPC đang được dùng ở luồng khác: `Basket.API` gọi `Discount.Grpc` để trừ giảm giá khi người dùng lưu giỏ hàng (`StoreBasket`). Chức năng đồng bộ giá chỉ cập nhật lại giá item trong giỏ theo giá mới từ Catalog, không cần truy vấn lại thông tin giảm giá.

Lý do chọn RabbitMQ thay vì gRPC cho chức năng này:

- Một thay đổi giá có thể ảnh hưởng **nhiều giỏ hàng** và trong tương lai có thể ảnh hưởng nhiều service — mô hình publish/subscribe phù hợp hơn mô hình gọi điểm-điểm.
- Việc cập nhật giỏ hàng không cần kết quả trả về ngay cho người cập nhật sản phẩm — đây là xử lý bất đồng bộ, không nên chặn request `UpdateProduct`.
- Nếu dùng gRPC, `Catalog Service` sẽ phụ thuộc trực tiếp vào `Basket Service` (coupling chặt), đi ngược nguyên tắc tách rời giữa các microservice.

Tóm lại:

- **RabbitMQ**: công nghệ chính, dùng để publish và consume `ProductPriceChangedEvent` giữa Catalog và Basket.
- **API Gateway**: có sử dụng, để định tuyến request cập nhật sản phẩm từ client đến `Catalog.API`.
- **gRPC**: không sử dụng trực tiếp trong chức năng này, vì giao tiếp bất đồng bộ qua message broker phù hợp hơn.

## 4. Các công nghệ khác được sử dụng và vai trò

- **MassTransit**: framework messaging trừu tượng hóa RabbitMQ; quản lý exchange/queue, serialize message, retry; cung cấp `IPublishEndpoint` (phía Catalog) và `IConsumer<T>` (phía Basket).
- **Marten (PostgreSQL)**: document database của cả Catalog và Basket; phía Basket dùng LINQ query trên document `ShoppingCart` để tìm các giỏ hàng chứa sản phẩm bị đổi giá.
- **Redis (qua CachedBasketRepository)**: cache giỏ hàng; được làm mới tự động nhờ consumer lưu qua `IBasketRepository` đã được decorate, đảm bảo người dùng không thấy giá cũ từ cache.
- **MediatR (CQRS)**: `UpdateProductCommand` đi qua pipeline MediatR với `ValidationBehavior` và `LoggingBehavior` trước khi đến handler — nơi quyết định có publish event hay không.
- **Docker Compose**: bổ sung biến môi trường `MessageBroker__*` để container `catalog.api` kết nối được RabbitMQ (`ecommerce-mq`), và khai báo `depends_on: messagebroker`.

## Kết luận

Chức năng đồng bộ giá giỏ hàng đã đáp ứng các yêu cầu kỹ thuật của chức năng mới:

- Có integration event mới `ProductPriceChangedEvent` trong `BuildingBlocks.Messaging`.
- Có publisher theo CQRS trong slice `UpdateProduct` của `Catalog.API`, chỉ publish khi giá thực sự thay đổi.
- Có consumer `ProductPriceChangedEventHandler` trong `Basket.API` theo đúng mẫu consumer của `Ordering Service`.
- Có cập nhật database (PostgreSQL/Marten) và cache (Redis) một cách nhất quán nhờ decorator pattern.
- Có sử dụng RabbitMQ đúng vai trò giao tiếp bất đồng bộ giữa hai microservice.
- Đã kiểm thử end-to-end thành công trên môi trường Docker Compose.
