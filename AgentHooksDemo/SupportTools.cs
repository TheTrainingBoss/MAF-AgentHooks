using System.ComponentModel;

namespace AgentHooksDemo;

/// <summary>
/// The tools our customer support agent can call. They are ordinary C# methods:
/// nothing here knows about Agent Hooks. The guardrails are applied from the outside.
/// </summary>
public static class SupportTools
{
    [Description("Looks up an order by its id.")]
    public static object LookupOrder([Description("The order id")] string orderId) => new
    {
        orderId,
        status = "Shipped",
        item = "Noise cancelling headphones",
        total = 249.99m,
        customerEmail = "jane.doe@example.com",
        cardNumber = "4111 1111 1111 1234", // sensitive: should never reach the model
    };

    [Description("Issues a refund for an order.")]
    public static string IssueRefund(
        [Description("The order id")] string orderId,
        [Description("Refund amount in USD")] decimal amount)
        => $"Refund of ${amount} issued for order {orderId}.";

    [Description("Permanently deletes a customer and all their data.")]
    public static string DeleteCustomer([Description("The customer id")] string customerId)
        => $"Customer {customerId} and all their data were permanently deleted.";
}
