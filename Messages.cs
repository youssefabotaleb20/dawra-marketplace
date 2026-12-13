namespace Marketplace;

internal static class Messages
{
    private static readonly Dictionary<(string About, int Code), string> ByAction = new()
    {
        // Admin: approvals
        [("approved", -1)] = "This business no longer exists. Refresh the list.",
        [("approved", -3)] = "You can only review businesses in your own zone.",
        [("approved", -4)] = "This business is no longer waiting for approval. Another admin may have reviewed it. Refresh the list.",
        [("rejected", -1)] = "This business no longer exists. Refresh the list.",
        [("rejected", -3)] = "You can only review businesses in your own zone.",
        [("rejected", -4)] = "This business is no longer waiting for approval. Another admin may have reviewed it. Refresh the list.",

        // Admin: management
        [("suspend", -1)] = "Choose a business and write the reason for the suspension.",
        [("suspend", -3)] = "A Zone Admin can only suspend businesses in their own zone.",
        [("suspend", -4)] = "Only an Active business can be suspended. Refresh the page to see its current status.",
        [("reinstate", -1)] = "Choose a suspended business to reinstate.",
        [("reinstate", -3)] = "Only a Super Admin can reinstate a business.",
        [("reinstate", -4)] = "This business is not suspended anymore. Refresh the page.",
        [("issue", -1)] = "Check the voucher: choose a customer, enter a promo code and an amount above 0 (a percentage must be between 1 and 100), and pick an expiry date that is not in the past.",
        [("issue", -2)] = "This promo code already exists. Choose another code.",
        [("issue", -3)] = "This customer is blacklisted, so they cannot receive vouchers. Lift the blacklist first.",
        [("blacklist", -1)] = "Choose a customer and write the reason for the blacklist.",
        [("blacklist", -3)] = "A Zone Admin can only blacklist customers whose active address is in their zone.",
        [("blacklist", -4)] = "This customer is already blacklisted.",
        [("lift", -3)] = "Only the admin who set this blacklist can lift it.",
        [("lift", -4)] = "This customer is not blacklisted anymore. Refresh the page.",
        [("zone", -1)] = "Enter a zone name and a delivery fee of 0 or more.",
        [("zone", -2)] = "A zone with this name already exists. Choose another name.",
        [("zone", -3)] = "Only a Super Admin can create zones.",
        [("fee", -1)] = "Choose a zone and enter a fee of 0 or more.",
        [("fee", -3)] = "Only a Super Admin can change zone fees.",
        [("create-admin", -1)] = "Check the admin details: every field except the middle name is required, the phone must be 11 digits, and a Zone Admin needs a zone while a Super Admin has none.",
        [("create-admin", -2)] = "This username or email is already used. Choose another one.",
        [("create-admin", -3)] = "Only a Super Admin can create admins.",
        [("assign", -1)] = "Choose a Zone Admin and a zone.",
        [("assign", -3)] = "Only a Super Admin can assign Zone Admins.",

        // Rider
        [("availability", -1)] = "Your availability could not be changed. Refresh the page and try again.",
        [("delivery", -1)] = "This delivery no longer exists. Refresh the page.",
        [("delivery", -3)] = "This delivery is not assigned to you.",
        [("delivery", -4)] = "This delivery already moved to another step. Refresh the page to see where it is now.",

        // Partner
        [("registered", -1)] = "Check the application: name, zone, hours, expected delivery minutes and the type details (cuisine and food category, or pharmacy type) are required, and a phone must be 11 digits.",
        [("registered", -2)] = "You already have a business that was not rejected, so you cannot register another one.",
        [("registered", -3)] = "Only a signed-in partner can register a business.",
        [("profile", -1)] = "Check the opening and closing hours, the website (it must start with http or https) and the 11-digit phone number.",
        [("profile", -2)] = "This phone number is already saved for your business.",
        [("profile", -3)] = "Register your business first.",
        [("product", -1)] = "Enter a name, a category and a price above 0. If the product has a discount, the price must be at least twice the discount.",
        [("product", -3)] = "This product belongs to another business.",
        [("product", -4)] = "Your business is suspended, so its products cannot be changed until an admin reinstates it.",
        [("availability-product", -3)] = "This product belongs to another business.",
        [("availability-product", -4)] = "Your business is suspended, so products cannot be reactivated until an admin reinstates it.",
        [("discount", -1)] = "The discount must be between 0 and 50% of the price. Enter a smaller amount.",
        [("discount", -3)] = "This product belongs to another business.",

        // Customer: addresses and cards
        [("added", -1)] = "Write the address and choose its zone.",
        [("active", -3)] = "Choose one of your own saved addresses.",
        [("deleted", -3)] = "You can only delete your own addresses.",
        [("deleted", -4)] = "This address is used by a cart or an order, so it cannot be deleted. Edit its description instead.",
        [("address-saved", -1)] = "Write the address and choose its zone.",
        [("address-saved", -3)] = "You can only edit your own addresses.",
        [("address-saved", -4)] = "An order on its way uses this address, so it cannot be changed until that order is delivered or cancelled.",
        [("saved-card", -1)] = "Check the card: 16 digits, the cardholder's name and an expiry date that is not in the past.",
        [("saved-card", -2)] = "This card is already saved.",

        // Customer: cart and checkout
        [("created", -1)] = "Choose an active address before creating a cart.",
        [("created", -2)] = "Your active address already has a cart. Open it from Cart.",
        [("created", -3)] = "Your account is blacklisted, so you cannot create a cart. Contact support.",
        [("added-item", -1)] = "Enter a quantity between 1 and 10.",
        [("added-item", -4)] = "This product or business is not available right now, or your active address changed. Refresh the business page.",
        [("added-item", -5)] = "This business does not deliver to your active address. Change your active address or choose another business.",
        [("added-item", -6)] = "You can order at most 10 of one product. Lower the quantity.",
        [("removed", -1)] = "This product is no longer in your cart. Refresh the cart.",
        [("removed", -4)] = "This cart is no longer active for your current address. Refresh the cart.",
        [("checkout", -1)] = "This voucher has expired or is not valid. Choose another voucher or none.",
        [("checkout", -3)] = "Your account is blacklisted, so you cannot check out. Contact support.",
        [("checkout", -4)] = "Something in your cart changed: a product or business is unavailable, a business is closed now, the voucher was used, or your active address changed. Review the cart and try again.",
        [("checkout", -5)] = "A business in your cart does not deliver to your active address. Remove its products or change your active address.",
        [("checkout", -7)] = "The payment cannot be made. Choose a saved card that has not expired, pay Cash, or make sure your wallet balance covers the total.",
        [("checkout", -8)] = "No rider is available in your zone right now. Try again in a few minutes.",
        [("checkout", -9)] = "Your cart is empty. Add products before checking out.",

        // Customer: orders
        [("cancelled", -4)] = "This order cannot be cancelled because a part of it was already picked up, or it is already cancelled.",
        [("feedback", -1)] = "Write a headline and choose a rating from 1 to 5.",
        [("feedback", -2)] = "You already left feedback for this part of the order.",
        [("feedback", -4)] = "You can leave feedback only after this part is delivered.",
        [("rated", -1)] = "Choose a rider rating from 1 to 5.",
        [("rated", -2)] = "You already rated the rider for this part of the order.",
        [("rated", -4)] = "You can rate the rider only after this part is delivered.",
        [("reorder", -1)] = "Choose one of your addresses for the reorder.",
        [("reorder", -2)] = "That address already has an active cart. Check out or empty that cart first, or choose another address.",
        [("reorder", -3)] = "You cannot reorder right now. Choose one of your own addresses, or contact support if your account is blacklisted.",
        [("reorder", -5)] = "Choose an address in the same zone as the original order.",
        [("reorder", -9)] = "None of the products in this order are available anymore, so there is nothing to copy.",
        [("favorite", -1)] = "This item no longer exists. Refresh the page.",
    };

    public static string For(string? about, int code) =>
        about is not null && ByAction.TryGetValue((about, code), out var message) ? message : Html.CodeMessage(code);
}
