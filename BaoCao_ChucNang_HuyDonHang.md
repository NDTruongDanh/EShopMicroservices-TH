# Báo cáo chức năng mới: Hủy đơn hàng

## 1. Chức năng đã triển khai

Chức năng mới được triển khai là **Hủy đơn hàng** trong luồng đặt hàng của hệ thống EShopMicroservices.

Người dùng có thể vào trang danh sách đơn hàng trên `Shopping.Web` và bấm nút **Cancel** đối với các đơn hàng đang ở trạng thái `Pending`. Sau khi hủy thành công, trạng thái đơn hàng trong `Ordering Service` được cập nhật thành `Cancelled`.

Chức năng này áp dụng các kiến trúc/kỹ thuật chính của project:

- **Microservices**: chức năng thuộc nghiệp vụ đơn hàng và được xử lý trong `Ordering Service`.
- **CQRS**: thao tác hủy đơn hàng được triển khai bằng `CancelOrderCommand`, `CancelOrderCommandValidator` và `CancelOrderHandler`.
- **DDD**: logic nghiệp vụ hủy đơn hàng nằm trong aggregate `Order`, thông qua phương thức `Cancel(reason)`.
- **Event-driven**: khi đơn hàng bị hủy, hệ thống phát sinh domain event `OrderCancelledEvent` và publish integration event `OrderCancelledIntegrationEvent` qua RabbitMQ.
- **API Gateway**: `Shopping.Web` không gọi trực tiếp `Ordering.API`, mà gọi qua YARP API Gateway bằng route `/ordering-service/...`.

Các file chính đã thêm/cập nhật:

- `src/Services/Ordering/Ordering.Domain/Models/Order.cs`
- `src/Services/Ordering/Ordering.Domain/Events/OrderCancelledEvent.cs`
- `src/Services/Ordering/Ordering.Application/Orders/Commands/CancelOrder/CancelOrderCommand.cs`
- `src/Services/Ordering/Ordering.Application/Orders/Commands/CancelOrder/CancelOrderHandler.cs`
- `src/Services/Ordering/Ordering.Application/Orders/EventHandlers/Domain/OrderCancelledEventHandler.cs`
- `src/Services/Ordering/Ordering.API/Endpoints/CancelOrder.cs`
- `src/BuildingBlocks/BuildingBlocks.Messaging/Events/OrderCancelledIntegrationEvent.cs`
- `src/WebApps/Shopping.Web/Services/IOrderingService.cs`
- `src/WebApps/Shopping.Web/Pages/OrderList.cshtml`
- `src/WebApps/Shopping.Web/Pages/OrderList.cshtml.cs`

## 2. Mô tả ngắn luồng xử lý chức năng mới

Luồng xử lý chức năng hủy đơn hàng như sau:

1. Người dùng mở trang danh sách đơn hàng trong `Shopping.Web`.
2. Hệ thống hiển thị nút **Cancel** cho các đơn hàng có trạng thái `Pending`.
3. Khi người dùng bấm **Cancel**, `Shopping.Web` gửi request đến API Gateway:

```http
POST /ordering-service/orders/{orderId}/cancel
```

Body request:

```json
{
  "reason": "Cancelled by customer from Shopping.Web"
}
```

4. API Gateway chuyển tiếp request đến `Ordering.API`.
5. `Ordering.API` nhận request tại endpoint nội bộ:

```http
POST /orders/{id}/cancel
```

6. Endpoint tạo `CancelOrderCommand` và gửi command qua MediatR.
7. `CancelOrderCommandValidator` kiểm tra dữ liệu đầu vào:
   - `OrderId` không được rỗng.
   - `Reason` không được rỗng.
   - `Reason` tối đa 200 ký tự.
8. `CancelOrderHandler` tìm đơn hàng trong database của `Ordering Service`.
9. Nếu không tìm thấy đơn hàng, hệ thống trả lỗi `404 Not Found`.
10. Nếu tìm thấy, handler gọi phương thức domain:

```csharp
order.Cancel(command.Reason);
```

11. Aggregate `Order` kiểm tra quy tắc nghiệp vụ:
   - Không được hủy đơn hàng đã `Cancelled`.
   - Không được hủy đơn hàng đã `Completed`.
   - Chỉ đơn hàng `Pending` mới được hủy.
12. Nếu hợp lệ, trạng thái đơn hàng được đổi từ `Pending` sang `Cancelled`.
13. Aggregate phát sinh domain event `OrderCancelledEvent`.
14. Entity Framework interceptor dispatch domain event khi `SaveChangesAsync` được gọi.
15. `OrderCancelledEventHandler` nhận domain event và publish `OrderCancelledIntegrationEvent` qua RabbitMQ.
16. `Shopping.Web` redirect lại trang danh sách đơn hàng và hiển thị thông báo kết quả.
17. Khi tải lại danh sách, đơn hàng vừa hủy hiển thị trạng thái `Cancelled`.

## 3. Vai trò của RabbitMQ, gRPC và API Gateway trong chức năng này

### 3.1. Vai trò của API Gateway

API Gateway được sử dụng trong chức năng này.

Project dùng `YarpApiGateway` làm API Gateway. `Shopping.Web` không gọi trực tiếp đến địa chỉ của `Ordering.API`. Thay vào đó, web app gọi qua route:

```http
/ordering-service/orders/{orderId}/cancel
```

Trong cấu hình YARP, route `/ordering-service/{**catch-all}` được map đến `ordering-cluster`. Gateway sẽ bỏ prefix `/ordering-service` và chuyển request đến `Ordering.API`.

Vai trò cụ thể của API Gateway trong chức năng hủy đơn hàng:

- Cung cấp một điểm truy cập thống nhất cho frontend.
- Ẩn địa chỉ nội bộ của `Ordering.API`.
- Định tuyến request từ `Shopping.Web` đến đúng microservice xử lý nghiệp vụ đơn hàng.
- Giữ đúng mô hình microservices hiện tại của project, trong đó frontend giao tiếp với các service backend thông qua gateway.

Luồng gọi qua API Gateway:

```text
Shopping.Web
    -> YarpApiGateway
        -> Ordering.API
            -> CancelOrderCommandHandler
                -> Ordering database
```

### 3.2. Vai trò của RabbitMQ

RabbitMQ được sử dụng trong chức năng này để triển khai giao tiếp bất đồng bộ theo hướng event-driven.

Sau khi đơn hàng được hủy thành công, `Ordering Service` không chỉ cập nhật database mà còn phát ra sự kiện tích hợp:

```csharp
OrderCancelledIntegrationEvent
```

Event này chứa các thông tin chính:

- `OrderId`
- `CustomerId`
- `OrderName`
- `PreviousStatus`
- `CurrentStatus`
- `Reason`

Vai trò cụ thể của RabbitMQ:

- Là message broker trung gian để truyền sự kiện đơn hàng bị hủy.
- Giúp `Ordering Service` phát thông báo nghiệp vụ mà không cần gọi trực tiếp service khác.
- Cho phép các service khác trong tương lai có thể subscribe event này, ví dụ:
  - Notification Service gửi email thông báo hủy đơn.
  - Inventory Service hoàn lại số lượng tồn kho.
  - Payment Service xử lý hoàn tiền.
  - Audit/Reporting Service lưu lịch sử thay đổi trạng thái đơn hàng.
- Giảm coupling giữa `Ordering Service` và các service khác.

Luồng event-driven:

```text
Order.Cancel(reason)
    -> OrderCancelledEvent
        -> OrderCancelledEventHandler
            -> Publish OrderCancelledIntegrationEvent
                -> RabbitMQ
```

Trong chức năng hiện tại, RabbitMQ được dùng để **publish event** sau khi hủy đơn hàng. Chức năng này chưa thêm consumer mới, nhưng event đã sẵn sàng để các microservice khác consume khi hệ thống được mở rộng.

### 3.3. Vai trò của gRPC

gRPC **không được sử dụng trực tiếp** trong chức năng hủy đơn hàng.

Trong project hiện tại, gRPC đang được dùng ở luồng khác: `Basket.API` gọi `Discount.Grpc` để lấy thông tin mã giảm giá khi xử lý giỏ hàng. Tuy nhiên, chức năng hủy đơn hàng chỉ liên quan đến nghiệp vụ quản lý trạng thái đơn hàng trong `Ordering Service`, nên không cần gọi `Discount.Grpc`.

Lý do không dùng gRPC trong chức năng này:

- Hủy đơn hàng không cần truy vấn dữ liệu giảm giá.
- Không cần giao tiếp đồng bộ tốc độ cao với `Discount Service`.
- Nghiệp vụ chính nằm trong `Ordering Service`.
- Event sau khi hủy đơn phù hợp với RabbitMQ hơn vì đây là thông báo bất đồng bộ cho các service khác.

Tóm lại:

- **API Gateway**: có sử dụng, để định tuyến request từ `Shopping.Web` đến `Ordering.API`.
- **RabbitMQ**: có sử dụng, để publish event `OrderCancelledIntegrationEvent` sau khi hủy đơn hàng.
- **gRPC**: không sử dụng trong chức năng này, vì không cần giao tiếp với `Discount.Grpc`.

## Kết luận

Chức năng hủy đơn hàng đã đáp ứng các yêu cầu kỹ thuật của chức năng mới:

- Có API endpoint phù hợp.
- Có Command/Handler theo CQRS.
- Có validation dữ liệu đầu vào.
- Có cập nhật database thông qua trạng thái `Order.Status`.
- Có UI để người dùng thao tác trên `Shopping.Web`.
- Có sử dụng API Gateway đúng vai trò.
- Có sử dụng RabbitMQ để publish integration event.
- Có áp dụng DDD bằng cách đặt quy tắc hủy đơn hàng trong aggregate `Order`.
