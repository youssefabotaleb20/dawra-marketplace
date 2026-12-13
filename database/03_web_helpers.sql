/*
  Dawra Marketplace: read helpers for the website.
  Small views and functions that shape rows for the pages (lists, profiles, cart, order tracking).
  Run after 01_schema.sql and 02_seed_data.sql.
*/
USE DawraMarketplace;
GO

CREATE OR ALTER FUNCTION dbo.h_GetUserId (@username varchar(30))
RETURNS int
AS
BEGIN
    RETURN (SELECT u.user_id FROM dbo.Users u WHERE u.username = @username);
END;
GO

CREATE OR ALTER VIEW dbo.h_ZoneList
AS
SELECT z.zone_id, z.zone_name, z.delivery_fee
FROM dbo.Zone z;
GO

CREATE OR ALTER FUNCTION dbo.h_AdminProfile (@admin_id int)
RETURNS TABLE
AS RETURN
    SELECT ad.admin_id,
           CONCAT(u.first_name, ' ', u.last_name) AS admin_name,
           ad.role, ad.zone_id, z.zone_name
    FROM dbo.Admin ad
    JOIN dbo.Users u ON u.user_id = ad.admin_id
    LEFT JOIN dbo.Zone z ON z.zone_id = ad.zone_id
    WHERE ad.admin_id = @admin_id;
GO

CREATE OR ALTER VIEW dbo.h_AdminList
AS
SELECT ad.admin_id,
       CONCAT(u.first_name, ' ', u.last_name) AS admin_name,
       u.username, ad.role, z.zone_name
FROM dbo.Admin ad
JOIN dbo.Users u ON u.user_id = ad.admin_id
LEFT JOIN dbo.Zone z ON z.zone_id = ad.zone_id;
GO

-- One row per customer; the zone comes from the customer's active address, if any.
CREATE OR ALTER VIEW dbo.h_CustomerList
AS
SELECT cu.customer_id,
       CONCAT(u.first_name, ' ', u.last_name) AS customer_name,
       u.username, u.email, u.account_status,
       z.zone_name AS active_zone
FROM dbo.Customer cu
JOIN dbo.Users u ON u.user_id = cu.customer_id
LEFT JOIN dbo.Address ad ON ad.customer_id = cu.customer_id AND ad.is_active = 1
LEFT JOIN dbo.Zone z ON z.zone_id = ad.zone_id;
GO

CREATE OR ALTER VIEW dbo.h_BlacklistedCustomers
AS
SELECT bl.customer_id,
       CONCAT(cust.first_name, ' ', cust.last_name) AS customer_name,
       bl.reason, bl.admin_id,
       CONCAT(adm.first_name, ' ', adm.last_name) AS blacklisted_by
FROM dbo.Blacklist bl
JOIN dbo.Users cust ON cust.user_id = bl.customer_id
JOIN dbo.Users adm ON adm.user_id = bl.admin_id;
GO

CREATE OR ALTER VIEW dbo.h_SuspendedBusinesses
AS
SELECT b.business_id, b.name AS business_name, z.zone_name, b.suspension_reason
FROM dbo.Business b
JOIN dbo.Zone z ON z.zone_id = b.zone_id
WHERE b.status = 'Suspended';
GO

CREATE OR ALTER FUNCTION dbo.h_MyBusiness (@partner_id int)
RETURNS TABLE
AS RETURN
    SELECT b.business_id, b.name AS business_name, b.description, b.link_website,
           IIF(r.business_id IS NULL, 'Pharmacy', 'Restaurant') AS business_type,
           r.cuisine_type, r.food_category, p.pharmacy_type,
           b.zone_id, z.zone_name, b.opening_hour, b.closing_hour,
           b.expected_delivery_time, b.status, b.suspension_reason
    FROM dbo.Business b
    JOIN dbo.Zone z ON z.zone_id = b.zone_id
    LEFT JOIN dbo.Restaurant r ON r.business_id = b.business_id
    LEFT JOIN dbo.Pharmacy p ON p.business_id = b.business_id
    WHERE b.partner_id = @partner_id;
GO

CREATE OR ALTER FUNCTION dbo.h_BusinessPhones (@business_id int)
RETURNS TABLE
AS RETURN
    SELECT bp.phone FROM dbo.Business_Phone bp WHERE bp.business_id = @business_id;
GO

CREATE OR ALTER FUNCTION dbo.h_MyProducts (@partner_id int)
RETURNS TABLE
AS RETURN
    SELECT pr.product_id, pr.name AS product_name, pr.description, pr.category,
           pr.price, pr.discount_amount, pr.price - pr.discount_amount AS final_price,
           pr.is_available
    FROM dbo.Product pr
    JOIN dbo.Business b ON b.business_id = pr.business_id
    WHERE b.partner_id = @partner_id;
GO

CREATE OR ALTER FUNCTION dbo.h_RiderProfile (@rider_id int)
RETURNS TABLE
AS RETURN
    SELECT r.rider_id, CONCAT(u.first_name, ' ', u.last_name) AS rider_name,
           z.zone_name, r.vehicle_type, r.plate_no, r.is_available, u.account_status
    FROM dbo.Rider r
    JOIN dbo.Users u ON u.user_id = r.rider_id
    JOIN dbo.Zone z ON z.zone_id = r.zone_id
    WHERE r.rider_id = @rider_id;
GO

CREATE OR ALTER FUNCTION dbo.h_CustomerProfile (@customer_id int)
RETURNS TABLE
AS RETURN
    SELECT cu.customer_id, CONCAT(u.first_name, ' ', u.last_name) AS customer_name,
           u.account_status, cu.wallet_balance,
           ad.address_id AS active_address_id, ad.description AS active_address,
           z.zone_id AS active_zone_id, z.zone_name AS active_zone
    FROM dbo.Customer cu
    JOIN dbo.Users u ON u.user_id = cu.customer_id
    LEFT JOIN dbo.Address ad ON ad.customer_id = cu.customer_id AND ad.is_active = 1
    LEFT JOIN dbo.Zone z ON z.zone_id = ad.zone_id
    WHERE cu.customer_id = @customer_id;
GO

CREATE OR ALTER FUNCTION dbo.h_MyAddresses (@customer_id int)
RETURNS TABLE
AS RETURN
    SELECT ad.address_id, ad.description, ad.zone_id, z.zone_name, ad.is_active
    FROM dbo.Address ad
    JOIN dbo.Zone z ON z.zone_id = ad.zone_id
    WHERE ad.customer_id = @customer_id;
GO

-- Only the last four digits ever leave the database.
CREATE OR ALTER FUNCTION dbo.h_MyCards (@customer_id int)
RETURNS TABLE
AS RETURN
    SELECT c.card_id, c.card_holder_name, RIGHT(c.card_no, 4) AS last_four_digits, c.expiration_date
    FROM dbo.Card c
    WHERE c.customer_id = @customer_id;
GO

-- The customer's open cart for their current (active) address, or NULL.
CREATE OR ALTER FUNCTION dbo.h_MyActiveCart (@customer_id int)
RETURNS int
AS
BEGIN
    RETURN (
        SELECT TOP (1) ca.cart_id
        FROM dbo.Cart ca
        JOIN dbo.Address ad ON ad.address_id = ca.address_id AND ad.is_active = 1
        WHERE ca.customer_id = @customer_id AND ca.status = 'Active'
        ORDER BY ca.cart_id DESC);
END;
GO

CREATE OR ALTER FUNCTION dbo.h_CartItems (@cart_id int)
RETURNS TABLE
AS RETURN
    SELECT ci.product_id, pr.name AS product_name, b.business_id, b.name AS business_name,
           ci.quantity, ci.notes,
           pr.price - pr.discount_amount AS unit_price,
           ci.quantity * (pr.price - pr.discount_amount) AS line_total,
           pr.is_available
    FROM dbo.CartItem ci
    JOIN dbo.Product pr ON pr.product_id = ci.product_id
    JOIN dbo.Business b ON b.business_id = pr.business_id
    WHERE ci.cart_id = @cart_id;
GO

CREATE OR ALTER FUNCTION dbo.h_MyVouchers (@customer_id int)
RETURNS TABLE
AS RETURN
    SELECT v.voucher_id, v.promo_code, v.is_percentage, v.amount, v.expiry_date
    FROM dbo.Voucher v
    WHERE v.customer_id = @customer_id
      AND v.status = 'Unused'
      AND v.expiry_date >= CAST(GETDATE() AS date);
GO

CREATE OR ALTER FUNCTION dbo.h_BusinessDetails (@business_id int)
RETURNS TABLE
AS RETURN
    SELECT b.business_id, b.name AS business_name, b.description, b.link_website,
           z.zone_name, b.opening_hour, b.closing_hour,
           dbo.helper_Is_Open(b.opening_hour, b.closing_hour, CAST(GETDATE() AS time)) AS is_open_now,
           b.expected_delivery_time, b.status,
           rating.avg_rating, ISNULL(rating.number_of_ratings, 0) AS number_of_ratings
    FROM dbo.Business b
    JOIN dbo.Zone z ON z.zone_id = b.zone_id
    OUTER APPLY (
        SELECT CAST(AVG(CAST(f.rating AS decimal(10,2))) AS decimal(10,2)) AS avg_rating,
               COUNT(*) AS number_of_ratings
        FROM dbo.Feedback f
        JOIN dbo.SubOrder s ON s.suborder_id = f.suborder_id
        WHERE s.business_id = b.business_id
    ) rating
    WHERE b.business_id = @business_id;
GO

-- What a customer can order right now from one business.
CREATE OR ALTER FUNCTION dbo.h_BusinessProducts (@business_id int)
RETURNS TABLE
AS RETURN
    SELECT pr.product_id, pr.name AS product_name, pr.description, pr.category,
           pr.price, pr.discount_amount, pr.price - pr.discount_amount AS final_price
    FROM dbo.Product pr
    JOIN dbo.Business b ON b.business_id = pr.business_id AND b.status = 'Active'
    WHERE pr.business_id = @business_id AND pr.is_available = 1;
GO

-- Every part of one order, with its delivery progress, for the order tracker.
CREATE OR ALTER FUNCTION dbo.h_OrderSubOrders (@order_id int)
RETURNS TABLE
AS RETURN
    SELECT s.suborder_id, b.business_id, b.name AS business_name, s.status,
           s.total_price, s.delivery_fee,
           d.delivery_id,
           CASE WHEN ru.user_id IS NOT NULL THEN CONCAT(ru.first_name, ' ', ru.last_name) END AS rider_name,
           d.assigned_at, d.picked_up_at, d.delivered_at,
           b.expected_delivery_time,
           IIF(EXISTS (SELECT 1 FROM dbo.Feedback f WHERE f.suborder_id = s.suborder_id), 1, 0) AS has_feedback,
           d.rider_rating
    FROM dbo.SubOrder s
    JOIN dbo.Business b ON b.business_id = s.business_id
    LEFT JOIN dbo.Delivery d ON d.suborder_id = s.suborder_id
    LEFT JOIN dbo.Users ru ON ru.user_id = d.rider_id
    WHERE s.order_id = @order_id;
GO

-- Categories a customer can browse: those of available products in active businesses.
CREATE OR ALTER VIEW dbo.h_ProductCategories
AS
SELECT DISTINCT pr.category
FROM dbo.Product pr
JOIN dbo.Business b ON b.business_id = pr.business_id
WHERE pr.is_available = 1 AND b.status = 'Active';
GO
