namespace Shopping.Web.Pages
{
    public class OrderListModel
        (IOrderingService orderingService, ILogger<OrderListModel> logger)
        : PageModel
    {
        public IEnumerable<OrderModel> Orders { get; set; } = default!;
        [TempData]
        public string? StatusMessage { get; set; }

        public async Task<IActionResult> OnGetAsync()
        {
            // assumption customerId is passed in from the UI authenticated user swn
            var customerId = new Guid("58c49479-ec65-4de2-86e7-033c546291aa");

            var response = await orderingService.GetOrdersByCustomer(customerId);
            Orders = response.Orders;

            return Page();
        }

        public async Task<IActionResult> OnPostCancelAsync(Guid id)
        {
            try
            {
                await orderingService.CancelOrder(id, new CancelOrderRequest("Cancelled by customer from Shopping.Web"));
                StatusMessage = "Order cancelled successfully.";
            }
            catch (ApiException exception)
            {
                logger.LogWarning(exception, "Failed to cancel order {OrderId}", id);
                StatusMessage = "Order could not be cancelled.";
            }

            return RedirectToPage();
        }
    }
}
