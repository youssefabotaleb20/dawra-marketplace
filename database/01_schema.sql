/*
  Dawra Marketplace: database, tables, stored procedures, functions and views.
  Microsoft SQL Server (T-SQL). Run top to bottom on a fresh instance: it creates the
  DawraMarketplace database, builds every table (EXEC createAllTables) and every routine.
  Procedures return 0 on success and a negative code when a business rule fails.
*/
USE master;
GO
-- Section 4.1 a) Database creation statement
CREATE DATABASE DawraMarketplace;
GO
USE DawraMarketplace;
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- Section 4.1
CREATE PROCEDURE dbo.createAllTables

AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_createAllTables';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
CREATE TABLE dbo.Zone(
zone_id int IDENTITY(1,1) PRIMARY KEY,
zone_name varchar(50) NOT NULL UNIQUE,
delivery_fee decimal(10,2) NOT NULL CHECK(delivery_fee >= 0)
);

CREATE TABLE dbo.Users(
user_id int IDENTITY(1,1) PRIMARY KEY,
first_name varchar(30) NOT NULL,
middle_name varchar(30) NULL,
last_name varchar(30) NOT NULL,
username varchar(30) NOT NULL UNIQUE,
password varchar(30) NOT NULL,
email varchar(100) NOT NULL UNIQUE,
dob date NULL,
account_status varchar(20) NOT NULL DEFAULT 'Active' CHECK(account_status IN ('Active','Blacklisted'))
);

CREATE TABLE dbo.User_Phone(
user_id int NOT NULL REFERENCES dbo.Users(user_id),
phone char(11) NOT NULL,
PRIMARY KEY(user_id,phone)
);

CREATE TABLE dbo.Admin(
admin_id int PRIMARY KEY REFERENCES dbo.Users(user_id),
role varchar(20) NOT NULL DEFAULT 'Super Admin' CHECK(role IN ('Super Admin','Zone Admin')),
zone_id int NULL REFERENCES dbo.Zone(zone_id),
CHECK((role='Super Admin' AND zone_id IS NULL) OR (role='Zone Admin' AND zone_id IS NOT NULL))
);

CREATE TABLE dbo.Partner(
partner_id int PRIMARY KEY REFERENCES dbo.Users(user_id)
);

CREATE TABLE dbo.Rider(
rider_id int PRIMARY KEY REFERENCES dbo.Users(user_id),
vehicle_type varchar(30) NOT NULL,
plate_no varchar(15) NOT NULL UNIQUE,
license_no varchar(20) NOT NULL UNIQUE,
is_available bit NOT NULL DEFAULT 1,
zone_id int NOT NULL REFERENCES dbo.Zone(zone_id)
);

CREATE TABLE dbo.Customer(
customer_id int PRIMARY KEY REFERENCES dbo.Users(user_id),
wallet_balance decimal(10,2) NOT NULL DEFAULT 0 CHECK(wallet_balance >= 0)
);

CREATE TABLE dbo.Address(
address_id int IDENTITY(1,1) PRIMARY KEY,
description varchar(150) NOT NULL,
is_active bit NOT NULL DEFAULT 1,
customer_id int NOT NULL REFERENCES dbo.Customer(customer_id),
zone_id int NOT NULL REFERENCES dbo.Zone(zone_id)
);

CREATE TABLE dbo.Card(
card_id int IDENTITY(1,1) PRIMARY KEY,
card_no char(16) NOT NULL,
card_holder_name varchar(100) NOT NULL,
expiration_date date NOT NULL,
customer_id int NOT NULL REFERENCES dbo.Customer(customer_id),
UNIQUE(customer_id,card_no)
);

CREATE TABLE dbo.Business(
business_id int IDENTITY(1,1) PRIMARY KEY,
name varchar(100) NOT NULL,
description varchar(255) NULL,
link_website varchar(255) NULL,
opening_hour time NOT NULL,
closing_hour time NOT NULL,
expected_delivery_time int NOT NULL CHECK(expected_delivery_time > 0),
status varchar(20) NOT NULL DEFAULT 'Pending' CHECK(status IN ('Pending','Active','Suspended','Rejected')),
suspension_reason varchar(255) NULL,
partner_id int NOT NULL UNIQUE REFERENCES dbo.Partner(partner_id),
zone_id int NOT NULL REFERENCES dbo.Zone(zone_id)
);

CREATE TABLE dbo.Business_Phone(
business_id int NOT NULL REFERENCES dbo.Business(business_id),
phone char(11) NOT NULL,
PRIMARY KEY(business_id,phone)
);

CREATE TABLE dbo.Restaurant(
business_id int PRIMARY KEY REFERENCES dbo.Business(business_id),
cuisine_type varchar(50) NOT NULL,
food_category varchar(50) NOT NULL
);

CREATE TABLE dbo.Pharmacy(
business_id int PRIMARY KEY REFERENCES dbo.Business(business_id),
pharmacy_type varchar(50) NOT NULL
);

CREATE TABLE dbo.Blacklist(
customer_id int PRIMARY KEY REFERENCES dbo.Customer(customer_id),
admin_id int NOT NULL REFERENCES dbo.Admin(admin_id),
reason varchar(255) NOT NULL
);

CREATE TABLE dbo.Product(
product_id int IDENTITY(1,1) PRIMARY KEY,
name varchar(100) NOT NULL,
description varchar(255) NULL,
category varchar(50) NOT NULL,
price decimal(10,2) NOT NULL CHECK(price > 0),
discount_amount decimal(10,2) NOT NULL DEFAULT 0,
is_available bit NOT NULL DEFAULT 1,
business_id int NOT NULL REFERENCES dbo.Business(business_id),
CHECK(discount_amount >= 0 AND discount_amount <= 0.5 * price)
);

CREATE TABLE dbo.Favorite_Business(
customer_id int NOT NULL REFERENCES dbo.Customer(customer_id),
business_id int NOT NULL REFERENCES dbo.Business(business_id),
PRIMARY KEY(customer_id,business_id)
);

CREATE TABLE dbo.Favorite_Product(
customer_id int NOT NULL REFERENCES dbo.Customer(customer_id),
product_id int NOT NULL REFERENCES dbo.Product(product_id),
PRIMARY KEY(customer_id,product_id)
);

CREATE TABLE dbo.Voucher(
voucher_id int IDENTITY(1,1) PRIMARY KEY,
promo_code varchar(30) NOT NULL UNIQUE,
is_percentage bit NOT NULL,
amount decimal(10,2) NOT NULL CHECK(amount > 0),
expiry_date date NOT NULL,
status varchar(20) NOT NULL DEFAULT 'Unused' CHECK(status IN ('Unused','Used')),
customer_id int NOT NULL REFERENCES dbo.Customer(customer_id),
CHECK(is_percentage=0 OR amount BETWEEN 1 AND 100)
);

CREATE TABLE dbo.Cart(
cart_id int IDENTITY(1,1) PRIMARY KEY,
status varchar(20) NOT NULL DEFAULT 'Active' CHECK(status IN ('Active','Checked Out')),
created_at datetime NOT NULL DEFAULT GETDATE(),
customer_id int NOT NULL REFERENCES dbo.Customer(customer_id),
address_id int NOT NULL REFERENCES dbo.Address(address_id)
);

CREATE TABLE dbo.CartItem(
cart_id int NOT NULL REFERENCES dbo.Cart(cart_id),
product_id int NOT NULL REFERENCES dbo.Product(product_id),
quantity int NOT NULL CHECK(quantity BETWEEN 1 AND 10),
notes varchar(255) NULL,
unit_price decimal(10,2) NULL,
PRIMARY KEY(cart_id,product_id)
);

CREATE TABLE dbo.Orders(
order_id int IDENTITY(1,1) PRIMARY KEY,
order_date datetime NOT NULL,
status varchar(20) NOT NULL DEFAULT 'Placed' CHECK(status IN ('Placed','In Progress','Delivered','Cancelled')),
discount_amount decimal(10,2) NOT NULL DEFAULT 0,
total_amount decimal(10,2) NOT NULL,
cart_id int NOT NULL UNIQUE REFERENCES dbo.Cart(cart_id),
zone_id int NOT NULL REFERENCES dbo.Zone(zone_id),
voucher_id int NULL REFERENCES dbo.Voucher(voucher_id)
);

CREATE TABLE dbo.SubOrder(
suborder_id int IDENTITY(1,1) PRIMARY KEY,
status varchar(20) NOT NULL DEFAULT 'Placed' CHECK(status IN ('Placed','Assigned','Picked Up','Delivered','Cancelled')),
total_price decimal(10,2) NOT NULL,
delivery_fee decimal(10,2) NOT NULL,
order_id int NOT NULL REFERENCES dbo.Orders(order_id),
business_id int NOT NULL REFERENCES dbo.Business(business_id),
UNIQUE(order_id,business_id)
);

CREATE TABLE dbo.Delivery(
delivery_id int IDENTITY(1,1) PRIMARY KEY,
assigned_at datetime NOT NULL,
picked_up_at datetime NULL,
delivered_at datetime NULL,
tracking_time int NULL,
rider_rating int NULL CHECK(rider_rating BETWEEN 1 AND 5),
suborder_id int NOT NULL UNIQUE REFERENCES dbo.SubOrder(suborder_id),
rider_id int NOT NULL REFERENCES dbo.Rider(rider_id)
);

CREATE TABLE dbo.Payment(
payment_id int IDENTITY(1,1) PRIMARY KEY,
amount decimal(10,2) NOT NULL,
currency varchar(3) NOT NULL DEFAULT 'EGP' CHECK(currency='EGP'),
method varchar(20) NOT NULL CHECK(method IN ('Cash','Card','Wallet')),
transaction_date datetime NOT NULL,
refunded_amount decimal(10,2) NOT NULL DEFAULT 0,
order_id int NOT NULL UNIQUE REFERENCES dbo.Orders(order_id),
card_id int NULL REFERENCES dbo.Card(card_id),
CHECK(refunded_amount <= amount)
);

CREATE TABLE dbo.Feedback(
feedback_id int IDENTITY(1,1) PRIMARY KEY,
headline varchar(100) NOT NULL,
description varchar(500) NULL,
rating int NOT NULL CHECK(rating BETWEEN 1 AND 5),
feedback_date datetime NOT NULL DEFAULT GETDATE(),
suborder_id int NOT NULL UNIQUE REFERENCES dbo.SubOrder(suborder_id)
);
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO
DECLARE @build_rc int;
EXEC @build_rc=dbo.createAllTables;
IF @build_rc<>0 THROW 51001,'Table creation failed. Stop and inspect the fresh database.',1;
GO
CREATE PROCEDURE dbo.dropAllTables

AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_dropAllTables';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
DROP TABLE IF EXISTS dbo.Feedback;
DROP TABLE IF EXISTS dbo.Payment;
DROP TABLE IF EXISTS dbo.Delivery;
DROP TABLE IF EXISTS dbo.SubOrder;
DROP TABLE IF EXISTS dbo.Orders;
DROP TABLE IF EXISTS dbo.CartItem;
DROP TABLE IF EXISTS dbo.Cart;
DROP TABLE IF EXISTS dbo.Voucher;
DROP TABLE IF EXISTS dbo.Favorite_Product;
DROP TABLE IF EXISTS dbo.Favorite_Business;
DROP TABLE IF EXISTS dbo.Product;
DROP TABLE IF EXISTS dbo.Blacklist;
DROP TABLE IF EXISTS dbo.Pharmacy;
DROP TABLE IF EXISTS dbo.Restaurant;
DROP TABLE IF EXISTS dbo.Business_Phone;
DROP TABLE IF EXISTS dbo.Business;
DROP TABLE IF EXISTS dbo.Card;
DROP TABLE IF EXISTS dbo.Address;
DROP TABLE IF EXISTS dbo.Customer;
DROP TABLE IF EXISTS dbo.Rider;
DROP TABLE IF EXISTS dbo.Partner;
DROP TABLE IF EXISTS dbo.Admin;
DROP TABLE IF EXISTS dbo.User_Phone;
DROP TABLE IF EXISTS dbo.Users;
DROP TABLE IF EXISTS dbo.Zone;
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO
CREATE PROCEDURE dbo.dropAllProceduresFunctionsViews

AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_dropAllProceduresFunctionsVie';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
DECLARE @sql nvarchar(max) = N'';
SELECT @sql = @sql + CASE WHEN type='P' THEN N'DROP PROCEDURE ' WHEN type='V' THEN N'DROP VIEW ' ELSE N'DROP FUNCTION ' END
    + QUOTENAME(SCHEMA_NAME(schema_id)) + N'.' + QUOTENAME(name) + N';' + CHAR(10)
FROM sys.objects WHERE is_ms_shipped=0 AND type IN ('P','V','FN','IF','TF')
AND object_id <> @@PROCID;
EXEC sys.sp_executesql @sql;
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO

-- Section 4.1 helpers
CREATE FUNCTION dbo.helper_Is_Open(@opening_hour time, @closing_hour time, @now time)
RETURNS bit
AS
BEGIN
RETURN CASE WHEN @opening_hour=@closing_hour
OR (@opening_hour<@closing_hour AND @now>=@opening_hour AND @now<@closing_hour)
OR (@opening_hour>@closing_hour AND (@now>=@opening_hour OR @now<@closing_hour)) THEN 1 ELSE 0 END;
END;
GO
CREATE FUNCTION dbo.helper_Admin_Scope(@admin_id int, @zone_id int)
RETURNS bit
AS
BEGIN
RETURN CASE WHEN EXISTS(SELECT 1 FROM dbo.Admin a JOIN dbo.Users u ON u.user_id=a.admin_id
WHERE a.admin_id=@admin_id AND u.account_status='Active' AND (a.role='Super Admin' OR a.zone_id=@zone_id)) THEN 1 ELSE 0 END;
END;
GO
CREATE PROCEDURE dbo.helper_Refund
@order_id int, @requested decimal(10,2)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_helper_Refund';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
DECLARE @refund decimal(10,2), @method varchar(20), @customer_id int;
SELECT @refund=CASE WHEN @requested IS NULL OR @requested>p.amount-p.refunded_amount
THEN p.amount-p.refunded_amount ELSE @requested END, @method=p.method, @customer_id=c.customer_id
FROM dbo.Payment p WITH(UPDLOCK,HOLDLOCK)
JOIN dbo.Orders o ON o.order_id=p.order_id JOIN dbo.Cart c ON c.cart_id=o.cart_id WHERE p.order_id=@order_id;
IF @refund>0
BEGIN
 UPDATE dbo.Payment SET refunded_amount=refunded_amount+@refund WHERE order_id=@order_id;
 IF @method<>'Cash' UPDATE dbo.Customer SET wallet_balance=wallet_balance+@refund WHERE customer_id=@customer_id;
END;
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO
CREATE PROCEDURE dbo.helper_Refresh_Order
@order_id int
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_helper_Refresh_Order';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
DECLARE @status varchar(20), @rc int;
SELECT @status=CASE
WHEN COUNT(*)=SUM(CASE WHEN status='Cancelled' THEN 1 ELSE 0 END) THEN 'Cancelled'
WHEN SUM(CASE WHEN status NOT IN ('Cancelled','Delivered') THEN 1 ELSE 0 END)=0 THEN 'Delivered'
WHEN SUM(CASE WHEN status IN ('Picked Up','Delivered') THEN 1 ELSE 0 END)>0 THEN 'In Progress'
ELSE 'Placed' END FROM dbo.SubOrder WHERE order_id=@order_id;
UPDATE dbo.Orders SET status=@status WHERE order_id=@order_id;
IF @status='Cancelled'
BEGIN
 EXEC @rc=dbo.helper_Refund @order_id, NULL;
 IF @rc<>0 THROW 51001, 'Refund failed.',1;
 UPDATE v SET status='Unused' FROM dbo.Voucher v JOIN dbo.Orders o ON o.voucher_id=v.voucher_id WHERE o.order_id=@order_id;
 UPDATE dbo.Orders SET voucher_id=NULL WHERE order_id=@order_id;
END;
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO

-- Section 4.2
CREATE VIEW dbo.allBusinessProfiles
AS
SELECT b.business_id,b.name AS business_name,CASE WHEN r.business_id IS NOT NULL THEN 'Restaurant' ELSE 'Pharmacy' END AS business_type,z.zone_name,
u.first_name+' '+u.last_name AS partner_name,b.status,b.opening_hour,b.closing_hour
FROM dbo.Business b JOIN dbo.Zone z ON z.zone_id=b.zone_id JOIN dbo.Users u ON u.user_id=b.partner_id
LEFT JOIN dbo.Restaurant r ON r.business_id=b.business_id;
GO
CREATE VIEW dbo.BusinessesPerZone
AS
SELECT z.zone_id,z.zone_name,COUNT(b.business_id) AS business_count FROM dbo.Zone z
LEFT JOIN dbo.Business b ON b.zone_id=z.zone_id AND b.status='Active' GROUP BY z.zone_id,z.zone_name;
GO
CREATE VIEW dbo.BusinessRatingsSummary
AS
SELECT b.business_id,b.name AS business_name,AVG(CAST(f.rating AS decimal(10,2))) AS avg_rating,COUNT(f.feedback_id) AS ratings_count
FROM dbo.Business b LEFT JOIN dbo.SubOrder s ON s.business_id=b.business_id
LEFT JOIN dbo.Feedback f ON f.suborder_id=s.suborder_id GROUP BY b.business_id,b.name;
GO
CREATE VIEW dbo.ActiveVouchers
AS
SELECT voucher_id,promo_code,customer_id,is_percentage,amount,expiry_date FROM dbo.Voucher
WHERE status='Unused' AND expiry_date>=CAST(GETDATE() AS date);
GO
CREATE VIEW dbo.PendingBusinessApprovals
AS
SELECT business_id,business_name,business_type,zone_name,partner_name FROM dbo.allBusinessProfiles WHERE status='Pending' ;
GO
CREATE VIEW dbo.RiderPerformanceSummary
AS
SELECT r.rider_id,u.first_name+' '+u.last_name AS rider_name,z.zone_name,
COUNT(CASE WHEN s.status='Delivered' THEN d.delivery_id END) AS completed_deliveries,
AVG(CASE WHEN s.status='Delivered' THEN CAST(d.rider_rating AS decimal(10,2)) END) AS avg_rating
FROM dbo.Rider r JOIN dbo.Users u ON u.user_id=r.rider_id JOIN dbo.Zone z ON z.zone_id=r.zone_id
LEFT JOIN dbo.Delivery d ON d.rider_id=r.rider_id LEFT JOIN dbo.SubOrder s ON s.suborder_id=d.suborder_id
GROUP BY r.rider_id,u.first_name,u.last_name,z.zone_name;
GO
CREATE VIEW dbo.TopSellingProducts
AS
SELECT TOP (10) p.product_id,p.name AS product_name,b.name AS business_name,CASE WHEN r.business_id IS NOT NULL THEN 'Restaurant' ELSE 'Pharmacy' END AS business_type,
SUM(ci.quantity) AS units_sold,SUM(ci.quantity*ci.unit_price) AS total_revenue
FROM dbo.CartItem ci JOIN dbo.Orders o ON o.cart_id=ci.cart_id JOIN dbo.Product p ON p.product_id=ci.product_id
JOIN dbo.SubOrder s ON s.order_id=o.order_id AND s.business_id=p.business_id
JOIN dbo.Business b ON b.business_id=p.business_id LEFT JOIN dbo.Restaurant r ON r.business_id=b.business_id
WHERE s.status<>'Cancelled' GROUP BY p.product_id,p.name,b.name,r.business_id
ORDER BY SUM(ci.quantity) DESC,p.product_id;
GO
CREATE VIEW dbo.ZoneDeliveryPerformance
AS
SELECT z.zone_id,z.zone_name,COUNT(d.delivery_id) AS delivery_count,
AVG(CAST(d.tracking_time AS decimal(10,2))) AS avg_tracking_time FROM dbo.Zone z
LEFT JOIN (dbo.Orders o JOIN dbo.SubOrder s ON s.order_id=o.order_id AND s.status='Delivered'
JOIN dbo.Delivery d ON d.suborder_id=s.suborder_id) ON o.zone_id=z.zone_id GROUP BY z.zone_id,z.zone_name;
GO

-- Section 4.3
CREATE PROCEDURE dbo.Customer_Register
@first_name varchar(30), @middle_name varchar(30), @last_name varchar(30), @username varchar(30),
@password varchar(30), @email varchar(100), @phone char(11), @dob date
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_Customer_Register';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
IF NULLIF(LTRIM(RTRIM(@first_name)),'') IS NULL OR NULLIF(LTRIM(RTRIM(@last_name)),'') IS NULL OR NULLIF(LTRIM(RTRIM(@username)),'') IS NULL OR NULLIF(@password,'') IS NULL OR NULLIF(LTRIM(RTRIM(@email)),'') IS NULL OR @phone IS NULL OR LEN(@phone)<>11 OR @phone LIKE '%[^0-9]%' OR @dob>CAST(GETDATE() AS date)
    THROW 51001, 'Validation error (-1).', 1;
IF EXISTS(SELECT 1 FROM dbo.Users WITH(UPDLOCK,HOLDLOCK) WHERE username=@username OR email=@email)
    THROW 51002, 'Validation error (-2).', 1;
INSERT dbo.Users(first_name,middle_name,last_name,username,password,email,dob)
VALUES(@first_name,@middle_name,@last_name,@username,@password,@email,@dob);
DECLARE @new_user_id int=CAST(SCOPE_IDENTITY() AS int);
INSERT dbo.User_Phone(user_id,phone) VALUES(@new_user_id,@phone);
INSERT dbo.Customer(customer_id) VALUES(@new_user_id);
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO
CREATE PROCEDURE dbo.Partner_Register
@first_name varchar(30), @middle_name varchar(30), @last_name varchar(30), @username varchar(30),
@password varchar(30), @email varchar(100), @phone char(11), @dob date
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_Partner_Register';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
IF NULLIF(LTRIM(RTRIM(@first_name)),'') IS NULL OR NULLIF(LTRIM(RTRIM(@last_name)),'') IS NULL OR NULLIF(LTRIM(RTRIM(@username)),'') IS NULL OR NULLIF(@password,'') IS NULL OR NULLIF(LTRIM(RTRIM(@email)),'') IS NULL OR @phone IS NULL OR LEN(@phone)<>11 OR @phone LIKE '%[^0-9]%' OR @dob>CAST(GETDATE() AS date)
    THROW 51001, 'Validation error (-1).', 1;
IF EXISTS(SELECT 1 FROM dbo.Users WITH(UPDLOCK,HOLDLOCK) WHERE username=@username OR email=@email)
    THROW 51002, 'Validation error (-2).', 1;
INSERT dbo.Users(first_name,middle_name,last_name,username,password,email,dob)
VALUES(@first_name,@middle_name,@last_name,@username,@password,@email,@dob);
DECLARE @new_user_id int=CAST(SCOPE_IDENTITY() AS int);
INSERT dbo.User_Phone(user_id,phone) VALUES(@new_user_id,@phone);
INSERT dbo.Partner(partner_id) VALUES(@new_user_id);
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO
CREATE PROCEDURE dbo.Rider_Register
@first_name varchar(30), @middle_name varchar(30), @last_name varchar(30), @username varchar(30),
@password varchar(30), @email varchar(100), @phone char(11), @dob date,
@vehicle_type varchar(30), @plate_no varchar(15), @license_no varchar(20), @zone_id int
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_Rider_Register';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
IF NULLIF(LTRIM(RTRIM(@first_name)),'') IS NULL OR NULLIF(LTRIM(RTRIM(@last_name)),'') IS NULL OR NULLIF(LTRIM(RTRIM(@username)),'') IS NULL OR NULLIF(@password,'') IS NULL OR NULLIF(LTRIM(RTRIM(@email)),'') IS NULL OR @phone IS NULL OR LEN(@phone)<>11 OR @phone LIKE '%[^0-9]%' OR @dob>CAST(GETDATE() AS date)
    THROW 51001, 'Validation error (-1).', 1;
IF EXISTS(SELECT 1 FROM dbo.Users WITH(UPDLOCK,HOLDLOCK) WHERE username=@username OR email=@email)
    THROW 51002, 'Validation error (-2).', 1;
IF NULLIF(LTRIM(RTRIM(@vehicle_type)),'') IS NULL OR NULLIF(LTRIM(RTRIM(@plate_no)),'') IS NULL OR NULLIF(LTRIM(RTRIM(@license_no)),'') IS NULL OR NOT EXISTS(SELECT 1 FROM dbo.Zone WHERE zone_id=@zone_id)
    THROW 51001, 'Validation error (-1).', 1;
IF EXISTS(SELECT 1 FROM dbo.Rider WITH(UPDLOCK,HOLDLOCK) WHERE plate_no=@plate_no OR license_no=@license_no)
    THROW 51002, 'Validation error (-2).', 1;
INSERT dbo.Users(first_name,middle_name,last_name,username,password,email,dob)
VALUES(@first_name,@middle_name,@last_name,@username,@password,@email,@dob);
DECLARE @new_user_id int=CAST(SCOPE_IDENTITY() AS int);
INSERT dbo.User_Phone(user_id,phone) VALUES(@new_user_id,@phone);
INSERT dbo.Rider(rider_id,vehicle_type,plate_no,license_no,zone_id) VALUES(@new_user_id,@vehicle_type,@plate_no,@license_no,@zone_id);
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO
CREATE FUNCTION dbo.CustomerLoginValidation(@username varchar(30), @password varchar(30))
RETURNS bit
AS
BEGIN
RETURN CASE WHEN EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Customer t ON t.customer_id=u.user_id
WHERE u.username=@username AND u.password COLLATE Latin1_General_100_BIN2=@password COLLATE Latin1_General_100_BIN2
AND DATALENGTH(u.password)=DATALENGTH(@password) AND u.account_status='Active') THEN 1 ELSE 0 END;
END;
GO
CREATE FUNCTION dbo.PartnerLoginValidation(@username varchar(30), @password varchar(30))
RETURNS bit
AS
BEGIN
RETURN CASE WHEN EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Partner t ON t.partner_id=u.user_id
WHERE u.username=@username AND u.password COLLATE Latin1_General_100_BIN2=@password COLLATE Latin1_General_100_BIN2
AND DATALENGTH(u.password)=DATALENGTH(@password) AND u.account_status='Active') THEN 1 ELSE 0 END;
END;
GO
CREATE FUNCTION dbo.RiderLoginValidation(@username varchar(30), @password varchar(30))
RETURNS bit
AS
BEGIN
RETURN CASE WHEN EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Rider t ON t.rider_id=u.user_id
WHERE u.username=@username AND u.password COLLATE Latin1_General_100_BIN2=@password COLLATE Latin1_General_100_BIN2
AND DATALENGTH(u.password)=DATALENGTH(@password) AND u.account_status='Active') THEN 1 ELSE 0 END;
END;
GO
CREATE FUNCTION dbo.AdminLoginValidation(@username varchar(30), @password varchar(30))
RETURNS bit
AS
BEGIN
RETURN CASE WHEN EXISTS(SELECT 1 FROM dbo.Users u JOIN dbo.Admin t ON t.admin_id=u.user_id
WHERE u.username=@username AND u.password COLLATE Latin1_General_100_BIN2=@password COLLATE Latin1_General_100_BIN2
AND DATALENGTH(u.password)=DATALENGTH(@password) AND u.account_status='Active') THEN 1 ELSE 0 END;
END;
GO
CREATE PROCEDURE dbo.Change_Password
@user_id int, @old_password varchar(30), @new_password varchar(30), @new_password_repeat varchar(30), @success bit OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_Change_Password';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
SET @success=0;
IF NULLIF(@new_password,'') IS NULL OR @new_password COLLATE Latin1_General_100_BIN2<>@new_password_repeat COLLATE Latin1_General_100_BIN2 OR @new_password_repeat IS NULL OR DATALENGTH(@new_password)<>DATALENGTH(@new_password_repeat)
    THROW 51001, 'Validation error (-1).', 1;
IF NOT EXISTS(SELECT 1 FROM dbo.Users WITH(UPDLOCK,HOLDLOCK) WHERE user_id=@user_id AND password COLLATE Latin1_General_100_BIN2=@old_password COLLATE Latin1_General_100_BIN2 AND DATALENGTH(password)=DATALENGTH(@old_password))
    THROW 51001, 'Validation error (-3).', 1;
UPDATE dbo.Users SET password=@new_password WHERE user_id=@user_id;
SET @success=1;
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO

-- Section 4.4
CREATE PROCEDURE dbo.Create_Admin
@first_name varchar(30), @middle_name varchar(30), @last_name varchar(30), @username varchar(30),
@password varchar(30), @email varchar(100), @phone char(11), @dob date,
@role varchar(20), @zone_id int, @super_admin_id int
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_Create_Admin';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
IF NOT EXISTS(SELECT 1 FROM dbo.Admin a JOIN dbo.Users u ON u.user_id=a.admin_id WHERE a.admin_id=@super_admin_id AND a.role='Super Admin' AND u.account_status='Active')
    THROW 51003, 'Validation error (-3).', 1;
SET @role=COALESCE(@role,'Super Admin');
IF @role NOT IN ('Super Admin','Zone Admin') OR (@role='Super Admin' AND @zone_id IS NOT NULL) OR (@role='Zone Admin' AND NOT EXISTS(SELECT 1 FROM dbo.Zone WHERE zone_id=@zone_id))
    THROW 51001, 'Validation error (-1).', 1;
IF NULLIF(LTRIM(RTRIM(@first_name)),'') IS NULL OR NULLIF(LTRIM(RTRIM(@last_name)),'') IS NULL OR NULLIF(LTRIM(RTRIM(@username)),'') IS NULL OR NULLIF(@password,'') IS NULL OR NULLIF(LTRIM(RTRIM(@email)),'') IS NULL OR @phone IS NULL OR LEN(@phone)<>11 OR @phone LIKE '%[^0-9]%' OR @dob>CAST(GETDATE() AS date)
    THROW 51001, 'Validation error (-1).', 1;
IF EXISTS(SELECT 1 FROM dbo.Users WITH(UPDLOCK,HOLDLOCK) WHERE username=@username OR email=@email)
    THROW 51002, 'Validation error (-2).', 1;
INSERT dbo.Users(first_name,middle_name,last_name,username,password,email,dob)
VALUES(@first_name,@middle_name,@last_name,@username,@password,@email,@dob);
DECLARE @new_user_id int=CAST(SCOPE_IDENTITY() AS int);
INSERT dbo.User_Phone(user_id,phone) VALUES(@new_user_id,@phone);
INSERT dbo.Admin(admin_id,role,zone_id) VALUES(@new_user_id,@role,@zone_id);
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO
CREATE PROCEDURE dbo.Approve_Business
@business_id int, @admin_id int
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_Approve_Business';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
IF NOT EXISTS(SELECT 1 FROM dbo.Business WHERE business_id=@business_id AND dbo.helper_Admin_Scope(@admin_id,zone_id)=1)
    THROW 51003, 'Validation error (-3).', 1;
IF NOT EXISTS(SELECT 1 FROM dbo.Business WITH(UPDLOCK,HOLDLOCK) WHERE business_id=@business_id AND status='Pending')
    THROW 51004, 'Validation error (-4).', 1;
UPDATE dbo.Business SET status='Active' WHERE business_id=@business_id;
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO
CREATE PROCEDURE dbo.Reject_Business
@business_id int, @admin_id int
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_Reject_Business';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
IF NOT EXISTS(SELECT 1 FROM dbo.Business WHERE business_id=@business_id AND dbo.helper_Admin_Scope(@admin_id,zone_id)=1)
    THROW 51003, 'Validation error (-3).', 1;
IF NOT EXISTS(SELECT 1 FROM dbo.Business WITH(UPDLOCK,HOLDLOCK) WHERE business_id=@business_id AND status='Pending')
    THROW 51004, 'Validation error (-4).', 1;
UPDATE dbo.Business SET status='Rejected' WHERE business_id=@business_id;
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO
CREATE PROCEDURE dbo.Suspend_Business
@business_id int, @admin_id int, @reason varchar(255)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_Suspend_Business';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
IF NOT EXISTS(SELECT 1 FROM dbo.Business WHERE business_id=@business_id AND dbo.helper_Admin_Scope(@admin_id,zone_id)=1)
    THROW 51003, 'Validation error (-3).', 1;
IF NULLIF(LTRIM(RTRIM(@reason)),'') IS NULL
    THROW 51001, 'Validation error (-1).', 1;
IF NOT EXISTS(SELECT 1 FROM dbo.Business WITH(UPDLOCK,HOLDLOCK) WHERE business_id=@business_id AND status='Active')
    THROW 51004, 'Validation error (-4).', 1;

UPDATE dbo.Business SET status='Suspended',suspension_reason=@reason WHERE business_id=@business_id;
UPDATE dbo.Product SET is_available=0 WHERE business_id=@business_id;
DECLARE @affected TABLE(order_id int PRIMARY KEY, refund decimal(10,2));
INSERT @affected SELECT order_id,SUM(total_price+delivery_fee) FROM dbo.SubOrder WITH(UPDLOCK,HOLDLOCK)
WHERE business_id=@business_id AND status IN ('Placed','Assigned') GROUP BY order_id;
UPDATE dbo.SubOrder SET status='Cancelled' WHERE business_id=@business_id AND status IN ('Placed','Assigned');
DECLARE @order_id int,@refund decimal(10,2),@rc int;
WHILE EXISTS(SELECT 1 FROM @affected)
BEGIN
 SELECT TOP(1) @order_id=order_id,@refund=refund FROM @affected ORDER BY order_id;
 EXEC @rc=dbo.helper_Refund @order_id,@refund;
 IF @rc<>0 THROW 51001,'Refund failed.',1;
 EXEC @rc=dbo.helper_Refresh_Order @order_id;
 IF @rc<>0 THROW 51001,'Order status update failed.',1;
 DELETE FROM @affected WHERE order_id=@order_id;
END;
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO
CREATE PROCEDURE dbo.Reinstate_Business
@business_id int, @super_admin_id int
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_Reinstate_Business';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
IF NOT EXISTS(SELECT 1 FROM dbo.Admin a JOIN dbo.Users u ON u.user_id=a.admin_id WHERE a.admin_id=@super_admin_id AND a.role='Super Admin' AND u.account_status='Active')
    THROW 51003, 'Validation error (-3).', 1;
IF NOT EXISTS(SELECT 1 FROM dbo.Business WITH(UPDLOCK,HOLDLOCK) WHERE business_id=@business_id AND status='Suspended')
    THROW 51004, 'Validation error (-4).', 1;
UPDATE dbo.Business SET status='Active',suspension_reason=NULL WHERE business_id=@business_id;
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO
CREATE PROCEDURE dbo.Create_Zone
@zone_name varchar(50), @delivery_fee decimal(10,2), @super_admin_id int
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_Create_Zone';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
IF NOT EXISTS(SELECT 1 FROM dbo.Admin a JOIN dbo.Users u ON u.user_id=a.admin_id WHERE a.admin_id=@super_admin_id AND a.role='Super Admin' AND u.account_status='Active')
    THROW 51003, 'Validation error (-3).', 1;
IF NULLIF(LTRIM(RTRIM(@zone_name)),'') IS NULL OR @delivery_fee IS NULL OR @delivery_fee<0
    THROW 51001, 'Validation error (-1).', 1;
IF EXISTS(SELECT 1 FROM dbo.Zone WITH(UPDLOCK,HOLDLOCK) WHERE zone_name=@zone_name)
    THROW 51002, 'Validation error (-2).', 1;
INSERT dbo.Zone(zone_name,delivery_fee) VALUES(@zone_name,@delivery_fee);
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO
CREATE PROCEDURE dbo.Update_Zone_Fee
@zone_id int, @new_fee decimal(10,2), @super_admin_id int
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_Update_Zone_Fee';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
IF NOT EXISTS(SELECT 1 FROM dbo.Admin a JOIN dbo.Users u ON u.user_id=a.admin_id WHERE a.admin_id=@super_admin_id AND a.role='Super Admin' AND u.account_status='Active')
    THROW 51003, 'Validation error (-3).', 1;
IF @new_fee IS NULL OR @new_fee<0 OR NOT EXISTS(SELECT 1 FROM dbo.Zone WHERE zone_id=@zone_id)
    THROW 51001, 'Validation error (-1).', 1;
UPDATE dbo.Zone SET delivery_fee=@new_fee WHERE zone_id=@zone_id;
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO
CREATE PROCEDURE dbo.Assign_Admin_Zone
@admin_id int, @zone_id int, @super_admin_id int
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_Assign_Admin_Zone';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
IF NOT EXISTS(SELECT 1 FROM dbo.Admin a JOIN dbo.Users u ON u.user_id=a.admin_id WHERE a.admin_id=@super_admin_id AND a.role='Super Admin' AND u.account_status='Active')
    THROW 51003, 'Validation error (-3).', 1;
IF NOT EXISTS(SELECT 1 FROM dbo.Admin WHERE admin_id=@admin_id AND role='Zone Admin')
    THROW 51001, 'Validation error (-3).', 1;
IF NOT EXISTS(SELECT 1 FROM dbo.Zone WHERE zone_id=@zone_id)
    THROW 51001, 'Validation error (-1).', 1;
UPDATE dbo.Admin SET zone_id=@zone_id WHERE admin_id=@admin_id;
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO
CREATE PROCEDURE dbo.Issue_Voucher
@customer_id int, @promo_code varchar(30), @is_percentage bit, @amount decimal(10,2), @expiry_date date, @admin_id int
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_Issue_Voucher';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
IF NOT EXISTS(SELECT 1 FROM dbo.Admin a JOIN dbo.Users u ON u.user_id=a.admin_id WHERE admin_id=@admin_id AND u.account_status='Active') OR NOT EXISTS(SELECT 1 FROM dbo.Customer c JOIN dbo.Users u ON u.user_id=c.customer_id WHERE c.customer_id=@customer_id AND u.account_status='Active')
    THROW 51003, 'Validation error (-3).', 1;
IF NULLIF(LTRIM(RTRIM(@promo_code)),'') IS NULL OR @is_percentage IS NULL OR @amount IS NULL OR @amount<=0 OR (@is_percentage=1 AND (@amount<1 OR @amount>100)) OR @expiry_date IS NULL OR @expiry_date<CAST(GETDATE() AS date)
    THROW 51001, 'Validation error (-1).', 1;
IF EXISTS(SELECT 1 FROM dbo.Voucher WITH(UPDLOCK,HOLDLOCK) WHERE promo_code=@promo_code)
    THROW 51002, 'Validation error (-2).', 1;
INSERT dbo.Voucher(promo_code,is_percentage,amount,expiry_date,customer_id)
VALUES(@promo_code,@is_percentage,@amount,@expiry_date,@customer_id);
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO
CREATE PROCEDURE dbo.Blacklist_Customer
@customer_id int, @admin_id int, @reason varchar(255)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_Blacklist_Customer';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
IF NOT EXISTS(SELECT 1 FROM dbo.Admin a JOIN dbo.Users u ON u.user_id=a.admin_id WHERE a.admin_id=@admin_id AND u.account_status='Active' AND (a.role='Super Admin' OR EXISTS(SELECT 1 FROM dbo.Address ad WHERE ad.customer_id=@customer_id AND ad.zone_id=a.zone_id))) OR NOT EXISTS(SELECT 1 FROM dbo.Customer WHERE customer_id=@customer_id)
    THROW 51003, 'Validation error (-3).', 1;
IF NULLIF(LTRIM(RTRIM(@reason)),'') IS NULL
    THROW 51001, 'Validation error (-1).', 1;
IF EXISTS(SELECT 1 FROM dbo.Users WITH(UPDLOCK,HOLDLOCK) WHERE user_id=@customer_id AND account_status='Blacklisted')
    THROW 51004, 'Validation error (-4).', 1;

UPDATE dbo.Users SET account_status='Blacklisted' WHERE user_id=@customer_id;
INSERT dbo.Blacklist(customer_id,admin_id,reason) VALUES(@customer_id,@admin_id,@reason);
DECLARE @orders TABLE(order_id int PRIMARY KEY);
INSERT @orders SELECT o.order_id FROM dbo.Orders o WITH(UPDLOCK,HOLDLOCK) JOIN dbo.Cart c ON c.cart_id=o.cart_id
WHERE c.customer_id=@customer_id AND o.status<>'Cancelled'
AND NOT EXISTS(SELECT 1 FROM dbo.SubOrder s WHERE s.order_id=o.order_id AND s.status IN ('Picked Up','Delivered'));
DECLARE @order_id int,@rc int;
WHILE EXISTS(SELECT 1 FROM @orders)
BEGIN
 SELECT TOP(1) @order_id=order_id FROM @orders ORDER BY order_id;
 EXEC @rc=dbo.Cancel_Order @order_id;
 IF @rc<>0 THROW 51001,'Order cancellation failed.',1;
 DELETE FROM @orders WHERE order_id=@order_id;
END;
DELETE FROM dbo.Voucher WHERE customer_id=@customer_id AND status='Unused';
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO
CREATE PROCEDURE dbo.Lift_Customer_Blacklist
@customer_id int, @admin_id int
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_Lift_Customer_Blacklist';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
IF NOT EXISTS(SELECT 1 FROM dbo.Blacklist WITH(UPDLOCK,HOLDLOCK) WHERE customer_id=@customer_id AND admin_id=@admin_id)
    THROW 51003, 'Validation error (-3).', 1;
UPDATE dbo.Users SET account_status='Active' WHERE user_id=@customer_id;
DELETE FROM dbo.Blacklist WHERE customer_id=@customer_id;
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO
CREATE FUNCTION dbo.ZoneOrderReport(@zone_id int, @from_date date, @to_date date)
RETURNS TABLE
AS RETURN (
SELECT z.zone_id,z.zone_name,COUNT(o.order_id) AS number_of_orders,
AVG(o.total_amount) AS avg_order_total,COALESCE(SUM(x.commission),0) AS platform_commission
FROM dbo.Zone z LEFT JOIN dbo.Orders o ON o.zone_id=z.zone_id AND o.status<>'Cancelled' AND CAST(o.order_date AS date) BETWEEN @from_date AND @to_date
OUTER APPLY(SELECT SUM(s.total_price)*0.10 AS commission FROM dbo.SubOrder s WHERE s.order_id=o.order_id AND s.status<>'Cancelled') x
WHERE z.zone_id=@zone_id AND @from_date IS NOT NULL AND @to_date IS NOT NULL AND @from_date<=@to_date GROUP BY z.zone_id,z.zone_name
);
GO
CREATE FUNCTION dbo.TopRiders(@from_date date, @to_date date)
RETURNS TABLE
AS RETURN (
SELECT TOP(5) ROW_NUMBER() OVER(ORDER BY COUNT(*) DESC,r.rider_id) AS rider_rank,r.rider_id,
u.first_name+' '+u.last_name AS rider_name,COUNT(*) AS completed_delivery_count
FROM dbo.Rider r JOIN dbo.Users u ON u.user_id=r.rider_id JOIN dbo.Delivery d ON d.rider_id=r.rider_id
JOIN dbo.SubOrder s ON s.suborder_id=d.suborder_id WHERE s.status='Delivered' AND CAST(d.delivered_at AS date) BETWEEN @from_date AND @to_date AND @from_date IS NOT NULL AND @to_date IS NOT NULL AND @from_date<=@to_date
GROUP BY r.rider_id,u.first_name,u.last_name ORDER BY COUNT(*) DESC,r.rider_id
);
GO
CREATE FUNCTION dbo.Daily_Revenue_Report(@report_date date)
RETURNS TABLE
AS RETURN (
SELECT z.zone_name,CASE WHEN r.business_id IS NOT NULL THEN 'Restaurant' ELSE 'Pharmacy' END AS business_type,COUNT(*) AS number_of_suborders,
SUM(s.total_price) AS gross_sales,SUM(s.delivery_fee) AS delivery_fees,SUM(s.total_price)*0.10 AS platform_commission
FROM dbo.SubOrder s JOIN dbo.Orders o ON o.order_id=s.order_id JOIN dbo.Zone z ON z.zone_id=o.zone_id
JOIN dbo.Business b ON b.business_id=s.business_id LEFT JOIN dbo.Restaurant r ON r.business_id=b.business_id
WHERE s.status<>'Cancelled' AND CAST(o.order_date AS date)=@report_date GROUP BY z.zone_id,z.zone_name,CASE WHEN r.business_id IS NOT NULL THEN 'Restaurant' ELSE 'Pharmacy' END
);
GO

-- Section 4.5
CREATE PROCEDURE dbo.Register_Business
@partner_id int, @name varchar(100), @description varchar(255), @link_website varchar(255),
@zone_id int, @opening_hour time, @closing_hour time, @expected_delivery_time int, @phone char(11),
@business_type varchar(20), @cuisine_type varchar(50), @food_category varchar(50), @pharmacy_type varchar(50)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_Register_Business';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
IF NOT EXISTS(SELECT 1 FROM dbo.Partner WHERE partner_id=@partner_id)
    THROW 51003, 'Validation error (-3).', 1;
IF NULLIF(LTRIM(RTRIM(@name)),'') IS NULL OR @opening_hour IS NULL OR @closing_hour IS NULL OR @expected_delivery_time IS NULL OR @expected_delivery_time<=0 OR NOT EXISTS(SELECT 1 FROM dbo.Zone WHERE zone_id=@zone_id) OR @phone IS NULL OR LEN(@phone)<>11 OR @phone LIKE '%[^0-9]%' OR @business_type IS NULL OR @business_type NOT IN ('Restaurant','Pharmacy')
    THROW 51001, 'Validation error (-1).', 1;
IF (@business_type='Restaurant' AND (NULLIF(LTRIM(RTRIM(@cuisine_type)),'') IS NULL OR NULLIF(LTRIM(RTRIM(@food_category)),'') IS NULL)) OR (@business_type='Pharmacy' AND NULLIF(LTRIM(RTRIM(@pharmacy_type)),'') IS NULL)
    THROW 51001, 'Validation error (-1).', 1;
DECLARE @business_id int, @old_status varchar(20);
SELECT @business_id=business_id,@old_status=status FROM dbo.Business WITH(UPDLOCK,HOLDLOCK) WHERE partner_id=@partner_id;
IF @business_id IS NOT NULL AND @old_status<>'Rejected'
    THROW 51002, 'Validation error (-2).', 1;

IF @business_id IS NULL
BEGIN
 INSERT dbo.Business(name,description,link_website,opening_hour,closing_hour,expected_delivery_time,partner_id,zone_id)
 VALUES(@name,@description,@link_website,@opening_hour,@closing_hour,@expected_delivery_time,@partner_id,@zone_id);
 SET @business_id=CAST(SCOPE_IDENTITY() AS int);
END
ELSE
BEGIN
 DELETE FROM dbo.Business_Phone WHERE business_id=@business_id;
 DELETE FROM dbo.Restaurant WHERE business_id=@business_id;
 DELETE FROM dbo.Pharmacy WHERE business_id=@business_id;
 UPDATE dbo.Business SET name=@name,description=@description,link_website=@link_website,opening_hour=@opening_hour,
 closing_hour=@closing_hour,expected_delivery_time=@expected_delivery_time,status='Pending',suspension_reason=NULL,zone_id=@zone_id
 WHERE business_id=@business_id;
END;
INSERT dbo.Business_Phone(business_id,phone) VALUES(@business_id,@phone);
IF @business_type='Restaurant' INSERT dbo.Restaurant(business_id,cuisine_type,food_category) VALUES(@business_id,@cuisine_type,@food_category);
ELSE INSERT dbo.Pharmacy(business_id,pharmacy_type) VALUES(@business_id,@pharmacy_type);
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO
CREATE PROCEDURE dbo.Update_Business_Info
@business_id int, @opening_hour time, @closing_hour time, @phone char(11), @link_website varchar(255)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_Update_Business_Info';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
IF @opening_hour IS NULL OR @closing_hour IS NULL OR @phone IS NULL OR LEN(@phone)<>11 OR @phone LIKE '%[^0-9]%' OR NOT EXISTS(SELECT 1 FROM dbo.Business WHERE business_id=@business_id)
    THROW 51001, 'Validation error (-1).', 1;
IF EXISTS(SELECT 1 FROM dbo.Business_Phone WITH(UPDLOCK,HOLDLOCK) WHERE business_id=@business_id AND phone=@phone)
    THROW 51002, 'Validation error (-2).', 1;

UPDATE dbo.Business SET opening_hour=@opening_hour,closing_hour=@closing_hour,link_website=@link_website WHERE business_id=@business_id;
INSERT dbo.Business_Phone(business_id,phone) VALUES(@business_id,@phone);
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO
CREATE PROCEDURE dbo.Upsert_Product
@business_id int, @product_id int, @name varchar(100), @description varchar(255), @category varchar(50), @price decimal(10,2), @is_available bit
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_Upsert_Product';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
IF NOT EXISTS(SELECT 1 FROM dbo.Business WITH(UPDLOCK,HOLDLOCK) WHERE business_id=@business_id)
    THROW 51003, 'Validation error (-3).', 1;
IF EXISTS(SELECT 1 FROM dbo.Business WHERE business_id=@business_id AND status='Suspended')
    THROW 51004, 'Validation error (-4).', 1;
IF @product_id IS NOT NULL AND NOT EXISTS(SELECT 1 FROM dbo.Product WITH(UPDLOCK,HOLDLOCK) WHERE product_id=@product_id AND business_id=@business_id)
    THROW 51003, 'Validation error (-3).', 1;
IF NULLIF(LTRIM(RTRIM(@name)),'') IS NULL OR NULLIF(LTRIM(RTRIM(@category)),'') IS NULL OR @price IS NULL OR @price<=0 OR @is_available IS NULL OR EXISTS(SELECT 1 FROM dbo.Product WHERE product_id=@product_id AND discount_amount>0.5*@price)
    THROW 51001, 'Validation error (-1).', 1;

IF @product_id IS NULL INSERT dbo.Product(name,description,category,price,is_available,business_id) VALUES(@name,@description,@category,@price,@is_available,@business_id);
ELSE UPDATE dbo.Product SET name=@name,description=@description,category=@category,price=@price,is_available=@is_available WHERE product_id=@product_id;
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO
CREATE PROCEDURE dbo.Toggle_Product_Status
@product_id int, @is_available bit
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_Toggle_Product_Status';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
IF @is_available IS NULL OR NOT EXISTS(SELECT 1 FROM dbo.Product WHERE product_id=@product_id)
    THROW 51001, 'Validation error (-1).', 1;
IF @is_available=1 AND EXISTS(SELECT 1 FROM dbo.Product p JOIN dbo.Business b ON b.business_id=p.business_id WHERE p.product_id=@product_id AND b.status='Suspended')
    THROW 51004, 'Validation error (-4).', 1;
UPDATE dbo.Product SET is_available=@is_available WHERE product_id=@product_id;
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO
CREATE PROCEDURE dbo.Set_Product_Promotion
@product_id int, @discount_amount decimal(10,2)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_Set_Product_Promotion';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
IF @discount_amount IS NULL OR @discount_amount<0 OR NOT EXISTS(SELECT 1 FROM dbo.Product WITH(UPDLOCK,HOLDLOCK) WHERE product_id=@product_id AND @discount_amount<=0.5*price)
    THROW 51001, 'Validation error (-1).', 1;
UPDATE dbo.Product SET discount_amount=@discount_amount WHERE product_id=@product_id;
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO
CREATE FUNCTION dbo.BusinessSalesReport(@business_id int, @from_date date, @to_date date)
RETURNS TABLE
AS RETURN (
SELECT p.product_id,p.name AS product_name,SUM(ci.quantity) AS units_sold,SUM(ci.quantity*ci.unit_price) AS revenue_per_product
FROM dbo.Product p JOIN dbo.CartItem ci ON ci.product_id=p.product_id JOIN dbo.Orders o ON o.cart_id=ci.cart_id
JOIN dbo.SubOrder s ON s.order_id=o.order_id AND s.business_id=p.business_id
WHERE p.business_id=@business_id AND s.status<>'Cancelled' AND CAST(o.order_date AS date) BETWEEN @from_date AND @to_date AND @from_date IS NOT NULL AND @to_date IS NOT NULL AND @from_date<=@to_date
GROUP BY p.product_id,p.name
);
GO
CREATE FUNCTION dbo.BusinessFeedbackOverview(@business_id int)
RETURNS TABLE
AS RETURN (
SELECT AVG(CAST(f.rating AS decimal(10,2))) AS avg_rating,COUNT(f.feedback_id) AS number_of_feedbacks,
COUNT(CASE WHEN f.rating=5 THEN 1 END) AS five_star,COUNT(CASE WHEN f.rating=4 THEN 1 END) AS four_star,COUNT(CASE WHEN f.rating=3 THEN 1 END) AS three_star,COUNT(CASE WHEN f.rating=2 THEN 1 END) AS two_star,COUNT(CASE WHEN f.rating=1 THEN 1 END) AS one_star
FROM dbo.Business b LEFT JOIN dbo.SubOrder s ON s.business_id=b.business_id LEFT JOIN dbo.Feedback f ON f.suborder_id=s.suborder_id
WHERE b.business_id=@business_id GROUP BY b.business_id
);
GO

-- Section 4.6
CREATE PROCEDURE dbo.Add_Customer_Address
@customer_id int, @description varchar(150), @zone_id int
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_Add_Customer_Address';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
IF NOT EXISTS(SELECT 1 FROM dbo.Customer WHERE customer_id=@customer_id)
    THROW 51003, 'Validation error (-3).', 1;
IF NULLIF(LTRIM(RTRIM(@description)),'') IS NULL OR NOT EXISTS(SELECT 1 FROM dbo.Zone WHERE zone_id=@zone_id)
    THROW 51001, 'Validation error (-1).', 1;

-- Serialize address changes for the same customer, including the first address.
DECLARE @lock_customer int;
SELECT @lock_customer=customer_id FROM dbo.Customer WITH(UPDLOCK,HOLDLOCK) WHERE customer_id=@customer_id;
UPDATE dbo.Address SET is_active=0 WHERE customer_id=@customer_id AND is_active=1;
INSERT dbo.Address(description,customer_id,zone_id) VALUES(@description,@customer_id,@zone_id);
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO
CREATE PROCEDURE dbo.Update_Delete_Customer_Address
@customer_id int, @address_id int, @description varchar(150), @zone_id int, @action varchar(20)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_Update_Delete_Customer_Addres';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
IF NOT EXISTS(SELECT 1 FROM dbo.Address WITH(UPDLOCK,HOLDLOCK) WHERE address_id=@address_id AND customer_id=@customer_id)
    THROW 51003, 'Validation error (-3).', 1;
IF EXISTS(SELECT 1 FROM dbo.Cart c JOIN dbo.Orders o ON o.cart_id=c.cart_id WHERE c.address_id=@address_id AND o.status IN ('Placed','In Progress'))
    THROW 51004, 'Validation error (-4).', 1;
IF @action IS NULL OR @action NOT IN ('Update','Remove','Delete')
    THROW 51001, 'Validation error (-1).', 1;

IF @action='Update'
BEGIN
IF NULLIF(LTRIM(RTRIM(@description)),'') IS NULL OR NOT EXISTS(SELECT 1 FROM dbo.Zone WHERE zone_id=@zone_id)
    THROW 51001, 'Validation error (-1).', 1;

 UPDATE dbo.Address SET description=@description,zone_id=@zone_id WHERE address_id=@address_id;
END
ELSE
BEGIN
IF EXISTS(SELECT 1 FROM dbo.Cart WHERE address_id=@address_id)
    THROW 51004, 'Validation error (-4).', 1;

 DECLARE @was_active bit,@replacement int;
 SELECT @was_active=is_active FROM dbo.Address WHERE address_id=@address_id;
 DELETE FROM dbo.Address WHERE address_id=@address_id;
 IF @was_active=1
 BEGIN
  SELECT @replacement=MIN(address_id) FROM dbo.Address WHERE customer_id=@customer_id;
  UPDATE dbo.Address SET is_active=1 WHERE address_id=@replacement;
 END;
END;
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO
CREATE PROCEDURE dbo.Change_Active_Address
@customer_id int, @new_address_id int
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_Change_Active_Address';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
IF NOT EXISTS(SELECT 1 FROM dbo.Customer WHERE customer_id=@customer_id)
    THROW 51003, 'Validation error (-3).', 1;
IF NOT EXISTS(SELECT 1 FROM dbo.Address WHERE address_id=@new_address_id AND customer_id=@customer_id)
    THROW 51003, 'Validation error (-3).', 1;

DECLARE @lock_customer int;
SELECT @lock_customer=customer_id FROM dbo.Customer WITH(UPDLOCK,HOLDLOCK) WHERE customer_id=@customer_id;
UPDATE dbo.Address SET is_active=0 WHERE customer_id=@customer_id AND is_active=1;
UPDATE dbo.Address SET is_active=1 WHERE address_id=@new_address_id;
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO
CREATE PROCEDURE dbo.Add_Card
@customer_id int, @card_no char(16), @card_holder_name varchar(100), @expiration_date date
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_Add_Card';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
IF NOT EXISTS(SELECT 1 FROM dbo.Customer WHERE customer_id=@customer_id)
    THROW 51003, 'Validation error (-3).', 1;
IF @card_no IS NULL OR LEN(@card_no)<>16 OR @card_no LIKE '%[^0-9]%' OR NULLIF(LTRIM(RTRIM(@card_holder_name)),'') IS NULL OR @expiration_date IS NULL OR @expiration_date<CAST(GETDATE() AS date)
    THROW 51001, 'Validation error (-1).', 1;
IF EXISTS(SELECT 1 FROM dbo.Card WITH(UPDLOCK,HOLDLOCK) WHERE customer_id=@customer_id AND card_no=@card_no)
    THROW 51002, 'Validation error (-2).', 1;
INSERT dbo.Card(card_no,card_holder_name,expiration_date,customer_id) VALUES(@card_no,@card_holder_name,@expiration_date,@customer_id);
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO
CREATE PROCEDURE dbo.Create_Cart
@customer_id int
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_Create_Cart';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
IF NOT EXISTS(SELECT 1 FROM dbo.Customer c JOIN dbo.Users u WITH(UPDLOCK,HOLDLOCK) ON u.user_id=c.customer_id WHERE c.customer_id=@customer_id AND u.account_status='Active')
    THROW 51003, 'Validation error (-3).', 1;

DECLARE @address_id int;
SELECT @address_id=address_id FROM dbo.Address WITH(UPDLOCK,HOLDLOCK) WHERE customer_id=@customer_id AND is_active=1;
IF @address_id IS NULL
    THROW 51001, 'Validation error (-1).', 1;
IF EXISTS(SELECT 1 FROM dbo.Cart WITH(UPDLOCK,HOLDLOCK) WHERE address_id=@address_id AND status='Active')
    THROW 51002, 'Validation error (-2).', 1;

INSERT dbo.Cart(customer_id,address_id) VALUES(@customer_id,@address_id);
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO
CREATE PROCEDURE dbo.Add_To_Cart
@cart_id int, @product_id int, @quantity int, @notes varchar(255)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_Add_To_Cart';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
DECLARE @customer_id int,@address_id int,@zone_id int,@cart_status varchar(20),@is_active bit;
SELECT @customer_id=c.customer_id,@address_id=c.address_id,@cart_status=c.status,@zone_id=a.zone_id,@is_active=a.is_active
FROM dbo.Cart c WITH(UPDLOCK,HOLDLOCK) JOIN dbo.Address a WITH(UPDLOCK,HOLDLOCK) ON a.address_id=c.address_id AND a.customer_id=c.customer_id WHERE c.cart_id=@cart_id;
IF @customer_id IS NULL
    THROW 51001, 'Validation error (-1).', 1;
IF NOT EXISTS(SELECT 1 FROM dbo.Customer c JOIN dbo.Users u WITH(UPDLOCK,HOLDLOCK) ON u.user_id=c.customer_id WHERE c.customer_id=@customer_id AND u.account_status='Active')
    THROW 51003, 'Validation error (-3).', 1;
IF @cart_status<>'Active'
    THROW 51004, 'Validation error (-4).', 1;
IF @is_active<>1
    THROW 51004, 'Validation error (-3).', 1;
IF @quantity IS NULL OR @quantity<1
    THROW 51001, 'Validation error (-1).', 1;
IF EXISTS(SELECT 1 FROM dbo.Product p JOIN dbo.Business b ON b.business_id=p.business_id WHERE p.product_id=@product_id AND b.zone_id<>@zone_id)
    THROW 51005, 'Validation error (-5).', 1;
IF NOT EXISTS(SELECT 1 FROM dbo.Product p WITH(UPDLOCK,HOLDLOCK) JOIN dbo.Business b ON b.business_id=p.business_id WHERE p.product_id=@product_id AND p.is_available=1 AND b.status='Active')
    THROW 51004, 'Validation error (-4).', 1;
DECLARE @old_quantity int;
SELECT @old_quantity=quantity FROM dbo.CartItem WITH(UPDLOCK,HOLDLOCK) WHERE cart_id=@cart_id AND product_id=@product_id;
IF CAST(COALESCE(@old_quantity,0) AS bigint)+@quantity>10
    THROW 51006, 'Validation error (-6).', 1;

IF @old_quantity IS NULL INSERT dbo.CartItem(cart_id,product_id,quantity,notes) VALUES(@cart_id,@product_id,@quantity,@notes);
ELSE UPDATE dbo.CartItem SET quantity=quantity+@quantity,notes=COALESCE(@notes,notes) WHERE cart_id=@cart_id AND product_id=@product_id;
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO
CREATE PROCEDURE dbo.Remove_From_Cart
@cart_id int, @product_id int
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_Remove_From_Cart';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
DECLARE @customer_id int,@address_id int,@zone_id int,@cart_status varchar(20),@is_active bit;
SELECT @customer_id=c.customer_id,@address_id=c.address_id,@cart_status=c.status,@zone_id=a.zone_id,@is_active=a.is_active
FROM dbo.Cart c WITH(UPDLOCK,HOLDLOCK) JOIN dbo.Address a WITH(UPDLOCK,HOLDLOCK) ON a.address_id=c.address_id AND a.customer_id=c.customer_id WHERE c.cart_id=@cart_id;
IF @customer_id IS NULL
    THROW 51001, 'Validation error (-1).', 1;
IF NOT EXISTS(SELECT 1 FROM dbo.Customer c JOIN dbo.Users u WITH(UPDLOCK,HOLDLOCK) ON u.user_id=c.customer_id WHERE c.customer_id=@customer_id AND u.account_status='Active')
    THROW 51003, 'Validation error (-3).', 1;
IF @cart_status<>'Active'
    THROW 51004, 'Validation error (-4).', 1;
IF @is_active<>1
    THROW 51004, 'Validation error (-3).', 1;
IF NOT EXISTS(SELECT 1 FROM dbo.CartItem WHERE cart_id=@cart_id AND product_id=@product_id)
    THROW 51009, 'Validation error (-9).', 1;
DELETE FROM dbo.CartItem WHERE cart_id=@cart_id AND product_id=@product_id;
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO
CREATE FUNCTION dbo.Calculate_Voucher_Discount(@voucher_id int, @order_subtotal decimal(10,2))
RETURNS decimal(10,2)
AS
BEGIN
IF @order_subtotal IS NULL OR @order_subtotal<0 RETURN -1;
DECLARE @discount decimal(19,4)=0;
SELECT @discount=CASE WHEN is_percentage=1 THEN CAST(@order_subtotal AS decimal(19,4))*amount/100 ELSE amount END
FROM dbo.Voucher WHERE voucher_id=@voucher_id AND status='Unused' AND expiry_date>=CAST(GETDATE() AS date);
IF @discount>@order_subtotal SET @discount=@order_subtotal;
RETURN CAST(@discount AS decimal(10,2));
END;
GO
CREATE PROCEDURE dbo.Checkout_Cart
@cart_id int, @voucher_id int, @payment_method varchar(20), @card_id int
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_Checkout_Cart';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
DECLARE @customer_id int,@address_id int,@zone_id int,@cart_status varchar(20),@is_active bit;
SELECT @customer_id=c.customer_id,@address_id=c.address_id,@cart_status=c.status,@zone_id=a.zone_id,@is_active=a.is_active
FROM dbo.Cart c WITH(UPDLOCK,HOLDLOCK) JOIN dbo.Address a WITH(UPDLOCK,HOLDLOCK) ON a.address_id=c.address_id AND a.customer_id=c.customer_id WHERE c.cart_id=@cart_id;
IF @customer_id IS NULL
    THROW 51001, 'Validation error (-1).', 1;
IF NOT EXISTS(SELECT 1 FROM dbo.Customer c JOIN dbo.Users u WITH(UPDLOCK,HOLDLOCK) ON u.user_id=c.customer_id WHERE c.customer_id=@customer_id AND u.account_status='Active')
    THROW 51003, 'Validation error (-3).', 1;
IF @cart_status<>'Active'
    THROW 51004, 'Validation error (-4).', 1;
IF @is_active<>1
    THROW 51004, 'Validation error (-3).', 1;
IF NOT EXISTS(SELECT 1 FROM dbo.CartItem WITH(UPDLOCK,HOLDLOCK) WHERE cart_id=@cart_id)
    THROW 51009, 'Validation error (-9).', 1;
IF EXISTS(SELECT 1 FROM dbo.CartItem ci JOIN dbo.Product p ON p.product_id=ci.product_id JOIN dbo.Business b ON b.business_id=p.business_id WHERE ci.cart_id=@cart_id AND b.zone_id<>@zone_id)
    THROW 51005, 'Validation error (-5).', 1;
IF EXISTS(SELECT 1 FROM dbo.CartItem ci JOIN dbo.Product p WITH(UPDLOCK,HOLDLOCK) ON p.product_id=ci.product_id JOIN dbo.Business b WITH(UPDLOCK,HOLDLOCK) ON b.business_id=p.business_id WHERE ci.cart_id=@cart_id AND (p.is_available=0 OR b.status<>'Active' OR dbo.helper_Is_Open(b.opening_hour,b.closing_hour,CAST(GETDATE() AS time))=0))
    THROW 51004, 'Validation error (-4).', 1;
IF @voucher_id IS NOT NULL AND NOT EXISTS(SELECT 1 FROM dbo.Voucher WITH(UPDLOCK,HOLDLOCK) WHERE voucher_id=@voucher_id AND customer_id=@customer_id AND status='Unused' AND expiry_date>=CAST(GETDATE() AS date))
    THROW 51001, 'Validation error (-1).', 1;
IF @payment_method IS NULL OR @payment_method NOT IN ('Cash','Card','Wallet')
    THROW 51001, 'Validation error (-7).', 1;
IF @payment_method='Card' AND NOT EXISTS(SELECT 1 FROM dbo.Card WITH(UPDLOCK,HOLDLOCK) WHERE card_id=@card_id AND customer_id=@customer_id AND expiration_date>=CAST(GETDATE() AS date))
    THROW 51007, 'Validation error (-7).', 1;

DECLARE @fee decimal(10,2),@subtotal decimal(10,2),@discount decimal(10,2),@total decimal(10,2),@businesses int;
SELECT @fee=delivery_fee FROM dbo.Zone WITH(HOLDLOCK) WHERE zone_id=@zone_id;
SELECT @subtotal=SUM(ci.quantity*(p.price-p.discount_amount)),@businesses=COUNT(DISTINCT p.business_id)
FROM dbo.CartItem ci JOIN dbo.Product p ON p.product_id=ci.product_id WHERE ci.cart_id=@cart_id;
SET @discount=dbo.Calculate_Voucher_Discount(@voucher_id,@subtotal);
SET @total=@subtotal+@fee*@businesses-@discount;
IF @payment_method='Wallet' AND NOT EXISTS(SELECT 1 FROM dbo.Customer WITH(UPDLOCK,HOLDLOCK) WHERE customer_id=@customer_id AND wallet_balance>=@total)
    THROW 51007, 'Validation error (-7).', 1;

-- Lock the zone's rider set until every assignment finishes. Recount after each delivery.
DECLARE @lock_rider int;
SELECT @lock_rider=rider_id FROM dbo.Rider WITH(UPDLOCK,HOLDLOCK) WHERE zone_id=@zone_id;
IF NOT EXISTS(SELECT 1 FROM dbo.Rider r JOIN dbo.Users u ON u.user_id=r.rider_id WHERE r.zone_id=@zone_id AND r.is_available=1 AND u.account_status='Active')
    THROW 51008, 'Validation error (-8).', 1;

UPDATE ci SET unit_price=p.price-p.discount_amount FROM dbo.CartItem ci JOIN dbo.Product p ON p.product_id=ci.product_id WHERE ci.cart_id=@cart_id;
INSERT dbo.Orders(order_date,discount_amount,total_amount,cart_id,zone_id,voucher_id)
VALUES(GETDATE(),@discount,@total,@cart_id,@zone_id,@voucher_id);
DECLARE @order_id int=CAST(SCOPE_IDENTITY() AS int);
INSERT dbo.SubOrder(total_price,delivery_fee,order_id,business_id)
SELECT SUM(ci.quantity*ci.unit_price),@fee,@order_id,p.business_id
FROM dbo.CartItem ci JOIN dbo.Product p ON p.product_id=ci.product_id WHERE ci.cart_id=@cart_id GROUP BY p.business_id;
DECLARE @pending TABLE(suborder_id int PRIMARY KEY);
INSERT @pending SELECT suborder_id FROM dbo.SubOrder WHERE order_id=@order_id;
DECLARE @suborder_id int,@rider_id int;
WHILE EXISTS(SELECT 1 FROM @pending)
BEGIN
 SELECT TOP(1) @suborder_id=suborder_id FROM @pending ORDER BY suborder_id;
 SET @rider_id=NULL;
 SELECT TOP(1) @rider_id=r.rider_id FROM dbo.Rider r JOIN dbo.Users u ON u.user_id=r.rider_id
 OUTER APPLY(SELECT COUNT(*) AS active_count FROM dbo.Delivery d JOIN dbo.SubOrder s ON s.suborder_id=d.suborder_id
 WHERE d.rider_id=r.rider_id AND s.status IN ('Assigned','Picked Up')) load
 WHERE r.zone_id=@zone_id AND r.is_available=1 AND u.account_status='Active' ORDER BY load.active_count,r.rider_id;
 IF @rider_id IS NULL THROW 51008,'No available rider.',1;
 INSERT dbo.Delivery(assigned_at,suborder_id,rider_id) VALUES(GETDATE(),@suborder_id,@rider_id);
 UPDATE dbo.SubOrder SET status='Assigned' WHERE suborder_id=@suborder_id;
 DELETE FROM @pending WHERE suborder_id=@suborder_id;
END;
UPDATE dbo.Voucher SET status='Used' WHERE voucher_id=@voucher_id;
INSERT dbo.Payment(amount,method,transaction_date,order_id,card_id)
VALUES(@total,@payment_method,GETDATE(),@order_id,CASE WHEN @payment_method='Card' THEN @card_id ELSE NULL END);
IF @payment_method='Wallet' UPDATE dbo.Customer SET wallet_balance=wallet_balance-@total WHERE customer_id=@customer_id;
UPDATE dbo.Cart SET status='Checked Out' WHERE cart_id=@cart_id;
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO
CREATE PROCEDURE dbo.Cancel_Order
@order_id int
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_Cancel_Order';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
IF NOT EXISTS(SELECT 1 FROM dbo.Orders WITH(UPDLOCK,HOLDLOCK) WHERE order_id=@order_id AND status<>'Cancelled') OR EXISTS(SELECT 1 FROM dbo.SubOrder WITH(UPDLOCK,HOLDLOCK) WHERE order_id=@order_id AND status IN ('Picked Up','Delivered'))
    THROW 51004, 'Validation error (-4).', 1;

UPDATE dbo.SubOrder SET status='Cancelled' WHERE order_id=@order_id AND status IN ('Placed','Assigned');
DECLARE @rc int;
EXEC @rc=dbo.helper_Refresh_Order @order_id;
IF @rc<>0 THROW 51001,'Cancellation failed.',1;
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO
CREATE PROCEDURE dbo.Reorder
@order_id int, @address_id int
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_Reorder';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
DECLARE @customer_id int,@zone_id int,@old_cart_id int;
SELECT @customer_id=c.customer_id,@zone_id=o.zone_id,@old_cart_id=o.cart_id FROM dbo.Orders o JOIN dbo.Cart c ON c.cart_id=o.cart_id WHERE o.order_id=@order_id;
IF NOT EXISTS(SELECT 1 FROM dbo.Customer c JOIN dbo.Users u WITH(UPDLOCK,HOLDLOCK) ON u.user_id=c.customer_id WHERE c.customer_id=@customer_id AND u.account_status='Active')
    THROW 51003, 'Validation error (-3).', 1;
IF NOT EXISTS(SELECT 1 FROM dbo.Address WITH(UPDLOCK,HOLDLOCK) WHERE address_id=@address_id AND customer_id=@customer_id)
    THROW 51003, 'Validation error (-3).', 1;
IF EXISTS(SELECT 1 FROM dbo.Address WHERE address_id=@address_id AND zone_id<>@zone_id)
    THROW 51005, 'Validation error (-5).', 1;
IF EXISTS(SELECT 1 FROM dbo.Cart WITH(UPDLOCK,HOLDLOCK) WHERE address_id=@address_id AND status='Active')
    THROW 51002, 'Validation error (-2).', 1;

DECLARE @copy TABLE(product_id int PRIMARY KEY,quantity int,notes varchar(255));
INSERT @copy SELECT ci.product_id,ci.quantity,ci.notes FROM dbo.CartItem ci JOIN dbo.Product p ON p.product_id=ci.product_id
JOIN dbo.Business b ON b.business_id=p.business_id WHERE ci.cart_id=@old_cart_id AND p.is_available=1
AND b.status='Active' AND b.zone_id=@zone_id;
IF NOT EXISTS(SELECT 1 FROM @copy)
    THROW 51009, 'Validation error (-9).', 1;

UPDATE dbo.Address SET is_active=0 WHERE customer_id=@customer_id AND is_active=1;
UPDATE dbo.Address SET is_active=1 WHERE address_id=@address_id;
INSERT dbo.Cart(customer_id,address_id) VALUES(@customer_id,@address_id);
DECLARE @cart_id int=CAST(SCOPE_IDENTITY() AS int);
INSERT dbo.CartItem(cart_id,product_id,quantity,notes) SELECT @cart_id,product_id,quantity,notes FROM @copy;
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO
CREATE PROCEDURE dbo.Submit_Feedback
@suborder_id int, @headline varchar(100), @description varchar(500), @rating int
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_Submit_Feedback';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
IF @rating IS NULL OR @rating NOT BETWEEN 1 AND 5 OR NULLIF(LTRIM(RTRIM(@headline)),'') IS NULL
    THROW 51001, 'Validation error (-1).', 1;
IF NOT EXISTS(SELECT 1 FROM dbo.SubOrder WITH(UPDLOCK,HOLDLOCK) WHERE suborder_id=@suborder_id AND status='Delivered')
    THROW 51004, 'Validation error (-4).', 1;
IF EXISTS(SELECT 1 FROM dbo.Feedback WHERE suborder_id=@suborder_id)
    THROW 51002, 'Validation error (-2).', 1;
INSERT dbo.Feedback(headline,description,rating,suborder_id) VALUES(@headline,@description,@rating,@suborder_id);
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO
CREATE PROCEDURE dbo.Rate_Rider
@suborder_id int, @rider_rating int
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_Rate_Rider';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
IF @rider_rating IS NULL OR @rider_rating NOT BETWEEN 1 AND 5
    THROW 51001, 'Validation error (-1).', 1;
IF NOT EXISTS(SELECT 1 FROM dbo.SubOrder WITH(UPDLOCK,HOLDLOCK) WHERE suborder_id=@suborder_id AND status='Delivered')
    THROW 51004, 'Validation error (-4).', 1;
IF EXISTS(SELECT 1 FROM dbo.Delivery WITH(UPDLOCK,HOLDLOCK) WHERE suborder_id=@suborder_id AND rider_rating IS NOT NULL)
    THROW 51002, 'Validation error (-2).', 1;
UPDATE dbo.Delivery SET rider_rating=@rider_rating WHERE suborder_id=@suborder_id;
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO
CREATE FUNCTION dbo.My_Order_History(@customer_id int)
RETURNS TABLE
AS RETURN (
SELECT o.order_id,o.order_date,z.zone_name,o.status,
(SELECT COUNT(*) FROM dbo.SubOrder s WHERE s.order_id=o.order_id) AS number_of_suborders,
o.discount_amount,o.total_amount,p.method AS payment_method,p.refunded_amount
FROM dbo.Orders o JOIN dbo.Cart c ON c.cart_id=o.cart_id JOIN dbo.Zone z ON z.zone_id=o.zone_id
LEFT JOIN dbo.Payment p ON p.order_id=o.order_id WHERE c.customer_id=@customer_id
);
GO
CREATE PROCEDURE dbo.Toggle_Favorite
@customer_id int, @item_id int, @item_type varchar(20)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_Toggle_Favorite';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
IF NOT EXISTS(SELECT 1 FROM dbo.Customer WHERE customer_id=@customer_id)
    THROW 51003, 'Validation error (-3).', 1;
IF @item_type IS NULL OR @item_type NOT IN ('Business','Product')
    THROW 51001, 'Validation error (-1).', 1;

IF @item_type='Business'
BEGIN
IF NOT EXISTS(SELECT 1 FROM dbo.Business WHERE business_id=@item_id)
    THROW 51001, 'Validation error (-1).', 1;

 IF EXISTS(SELECT 1 FROM dbo.Favorite_Business WITH(UPDLOCK,HOLDLOCK) WHERE customer_id=@customer_id AND business_id=@item_id)
 DELETE FROM dbo.Favorite_Business WHERE customer_id=@customer_id AND business_id=@item_id;
 ELSE INSERT dbo.Favorite_Business(customer_id,business_id) VALUES(@customer_id,@item_id);
END
ELSE
BEGIN
IF NOT EXISTS(SELECT 1 FROM dbo.Product WHERE product_id=@item_id)
    THROW 51001, 'Validation error (-1).', 1;

 IF EXISTS(SELECT 1 FROM dbo.Favorite_Product WITH(UPDLOCK,HOLDLOCK) WHERE customer_id=@customer_id AND product_id=@item_id)
 DELETE FROM dbo.Favorite_Product WHERE customer_id=@customer_id AND product_id=@item_id;
 ELSE INSERT dbo.Favorite_Product(customer_id,product_id) VALUES(@customer_id,@item_id);
END;
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO
CREATE FUNCTION dbo.My_Favorites(@customer_id int)
RETURNS TABLE
AS RETURN (
SELECT p.product_id,p.name AS product_name,b.name AS business_name,
CAST(CASE WHEN p.is_available=1 AND b.status='Active' THEN 1 ELSE 0 END AS bit) AS is_orderable
FROM dbo.Favorite_Product f JOIN dbo.Product p ON p.product_id=f.product_id JOIN dbo.Business b ON b.business_id=p.business_id
WHERE f.customer_id=@customer_id
);
GO
CREATE FUNCTION dbo.Recommended_Products(@customer_id int)
RETURNS TABLE
AS RETURN (
WITH category_history AS (
 SELECT p.category,SUM(ci.quantity) AS ordered_units FROM dbo.Orders o JOIN dbo.Cart c ON c.cart_id=o.cart_id
 JOIN dbo.CartItem ci ON ci.cart_id=c.cart_id JOIN dbo.Product p ON p.product_id=ci.product_id
 WHERE c.customer_id=@customer_id GROUP BY p.category)
SELECT TOP(10) p.product_id,p.name AS product_name,b.name AS business_name,p.category,p.price-p.discount_amount AS final_price
FROM dbo.Product p JOIN dbo.Business b ON b.business_id=p.business_id JOIN category_history h ON h.category=p.category
JOIN dbo.Address a ON a.zone_id=b.zone_id AND a.customer_id=@customer_id AND a.is_active=1
WHERE p.is_available=1 AND b.status='Active' AND NOT EXISTS(
 SELECT 1 FROM dbo.Orders o JOIN dbo.Cart c ON c.cart_id=o.cart_id JOIN dbo.CartItem ci ON ci.cart_id=c.cart_id
 WHERE c.customer_id=@customer_id AND ci.product_id=p.product_id)
ORDER BY h.ordered_units DESC,p.product_id
);
GO

-- Section 4.7
CREATE PROCEDURE dbo.Set_Rider_Availability
@rider_id int, @is_available bit
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_Set_Rider_Availability';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
IF @is_available IS NULL
    THROW 51001, 'Validation error (-1).', 1;
IF NOT EXISTS(SELECT 1 FROM dbo.Rider WHERE rider_id=@rider_id)
    THROW 51003, 'Validation error (-3).', 1;
UPDATE dbo.Rider SET is_available=@is_available WHERE rider_id=@rider_id;
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO
CREATE FUNCTION dbo.My_Active_Deliveries(@rider_id int)
RETURNS TABLE
AS RETURN (
SELECT d.delivery_id,o.order_id,s.suborder_id,b.name AS business_name,
u.first_name+' '+u.last_name AS customer_name,a.description AS address_description,z.zone_name,s.status,d.assigned_at
FROM dbo.Delivery d JOIN dbo.SubOrder s ON s.suborder_id=d.suborder_id JOIN dbo.Business b ON b.business_id=s.business_id
JOIN dbo.Orders o ON o.order_id=s.order_id JOIN dbo.Cart c ON c.cart_id=o.cart_id JOIN dbo.Users u ON u.user_id=c.customer_id
JOIN dbo.Address a ON a.address_id=c.address_id JOIN dbo.Zone z ON z.zone_id=o.zone_id
WHERE d.rider_id=@rider_id AND s.status IN ('Assigned','Picked Up')
);
GO
CREATE PROCEDURE dbo.Mark_Picked_Up
@delivery_id int
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_Mark_Picked_Up';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
DECLARE @suborder_id int,@order_id int,@status varchar(20),@rc int;
SELECT @suborder_id=s.suborder_id,@order_id=s.order_id,@status=s.status FROM dbo.Delivery d WITH(UPDLOCK,HOLDLOCK)
JOIN dbo.SubOrder s WITH(UPDLOCK,HOLDLOCK) ON s.suborder_id=d.suborder_id WHERE d.delivery_id=@delivery_id;
IF @status IS NULL OR @status<>'Assigned'
    THROW 51004, 'Validation error (-4).', 1;

UPDATE dbo.Delivery SET picked_up_at=GETDATE() WHERE delivery_id=@delivery_id;
UPDATE dbo.SubOrder SET status='Picked Up' WHERE suborder_id=@suborder_id;
EXEC @rc=dbo.helper_Refresh_Order @order_id;
IF @rc<>0 THROW 51001,'Order status update failed.',1;
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO
CREATE PROCEDURE dbo.Mark_Delivered
@delivery_id int
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    DECLARE @entry_trancount int = @@TRANCOUNT;
    DECLARE @savepoint varchar(32) = 'sp_Mark_Delivered';
    BEGIN TRY
        IF @entry_trancount = 0 BEGIN TRANSACTION;
        ELSE SAVE TRANSACTION @savepoint;
DECLARE @suborder_id int,@order_id int,@status varchar(20),@rc int;
SELECT @suborder_id=s.suborder_id,@order_id=s.order_id,@status=s.status FROM dbo.Delivery d WITH(UPDLOCK,HOLDLOCK)
JOIN dbo.SubOrder s WITH(UPDLOCK,HOLDLOCK) ON s.suborder_id=d.suborder_id WHERE d.delivery_id=@delivery_id;
IF @status IS NULL OR @status<>'Picked Up'
    THROW 51004, 'Validation error (-4).', 1;

UPDATE dbo.Delivery SET delivered_at=GETDATE(),tracking_time=DATEDIFF(minute,picked_up_at,GETDATE()) WHERE delivery_id=@delivery_id;
UPDATE dbo.SubOrder SET status='Delivered' WHERE suborder_id=@suborder_id;
EXEC @rc=dbo.helper_Refresh_Order @order_id;
IF @rc<>0 THROW 51001,'Order status update failed.',1;
        IF @entry_trancount = 0 COMMIT TRANSACTION;
        RETURN 0;
    END TRY
    BEGIN CATCH
        IF XACT_STATE() = -1 ROLLBACK TRANSACTION;
        ELSE IF XACT_STATE() = 1
        BEGIN
            IF @entry_trancount = 0 ROLLBACK TRANSACTION;
            ELSE ROLLBACK TRANSACTION @savepoint;
        END;
        DECLARE @error int = ERROR_NUMBER();
        IF @error BETWEEN 51001 AND 51009 RETURN 51000 - @error;
        IF @error IN (2601, 2627) RETURN -2;
        RETURN -1;
    END CATCH;
END;
GO
CREATE FUNCTION dbo.My_Earnings(@rider_id int, @from_date date, @to_date date)
RETURNS TABLE
AS RETURN (
SELECT COUNT(d.delivery_id) AS completed_deliveries,
COALESCE(SUM(s.delivery_fee),0) AS total_delivery_fees,COALESCE(SUM(s.delivery_fee)*0.80,0) AS total_earnings
FROM dbo.Rider r LEFT JOIN (dbo.Delivery d JOIN dbo.SubOrder s ON s.suborder_id=d.suborder_id AND s.status='Delivered')
ON d.rider_id=r.rider_id AND CAST(d.delivered_at AS date) BETWEEN @from_date AND @to_date
WHERE r.rider_id=@rider_id AND @from_date IS NOT NULL AND @to_date IS NOT NULL AND @from_date<=@to_date GROUP BY r.rider_id
);
GO
CREATE FUNCTION dbo.My_Rating_Summary(@rider_id int)
RETURNS TABLE
AS RETURN (
SELECT AVG(CAST(d.rider_rating AS decimal(10,2))) AS avg_rating,COUNT(d.rider_rating) AS ratings_count,
COUNT(CASE WHEN d.rider_rating=5 THEN 1 END) AS five_star,COUNT(CASE WHEN d.rider_rating=4 THEN 1 END) AS four_star,COUNT(CASE WHEN d.rider_rating=3 THEN 1 END) AS three_star,COUNT(CASE WHEN d.rider_rating=2 THEN 1 END) AS two_star,COUNT(CASE WHEN d.rider_rating=1 THEN 1 END) AS one_star
FROM dbo.Rider r LEFT JOIN dbo.Delivery d ON d.rider_id=r.rider_id WHERE r.rider_id=@rider_id GROUP BY r.rider_id
);
GO
CREATE FUNCTION dbo.My_Delivery_History(@rider_id int, @from_date date, @to_date date)
RETURNS TABLE
AS RETURN (
SELECT d.delivery_id,s.order_id,b.name AS business_name,s.status,d.assigned_at,d.picked_up_at,d.delivered_at,d.tracking_time
FROM dbo.Delivery d JOIN dbo.SubOrder s ON s.suborder_id=d.suborder_id JOIN dbo.Business b ON b.business_id=s.business_id
WHERE d.rider_id=@rider_id AND s.status IN ('Delivered','Cancelled') AND CAST(d.assigned_at AS date) BETWEEN @from_date AND @to_date AND @from_date IS NOT NULL AND @to_date IS NOT NULL AND @from_date<=@to_date
);
GO

-- Section 4.8
CREATE FUNCTION dbo.Search_Platform(@customer_id int, @keyword varchar(100))
RETURNS @result TABLE(business_id int, business_name varchar(100), priority int)
AS
BEGIN
IF NULLIF(LTRIM(RTRIM(@keyword)),'') IS NULL RETURN;
INSERT @result(business_id,business_name,priority)
SELECT b.business_id,b.name,
CASE WHEN b.name=@keyword THEN 1 WHEN LEFT(b.name,LEN(@keyword))=@keyword THEN 2 ELSE 3 END
FROM dbo.Business b JOIN dbo.Address a ON a.zone_id=b.zone_id AND a.customer_id=@customer_id AND a.is_active=1
WHERE b.status='Active' AND CHARINDEX(@keyword,b.name)>0
ORDER BY 3,b.name,b.business_id;
RETURN;
END;
GO
CREATE FUNCTION dbo.Reconcile_Order_Totals()
RETURNS TABLE
AS RETURN (
SELECT o.order_id,COALESCE(x.suborder_total,0)-o.discount_amount AS expected_total,
o.total_amount AS order_total,p.amount AS payment_amount FROM dbo.Orders o
OUTER APPLY(SELECT SUM(s.total_price+s.delivery_fee) AS suborder_total FROM dbo.SubOrder s WHERE s.order_id=o.order_id) x
LEFT JOIN dbo.Payment p ON p.order_id=o.order_id
WHERE o.total_amount<>COALESCE(x.suborder_total,0)-o.discount_amount OR p.amount<>o.total_amount OR p.payment_id IS NULL
);
GO
CREATE FUNCTION dbo.Nearby_Businesses_By_Category(@address_id int, @product_category varchar(50))
RETURNS @result TABLE(business_id int, business_name varchar(100), zone_name varchar(50), same_zone bit, zone_avg_delivery_time decimal(10,2))
AS
BEGIN
INSERT @result(business_id,business_name,zone_name,same_zone,zone_avg_delivery_time)
SELECT b.business_id,b.name,z.zone_name,
CAST(CASE WHEN a.zone_id=b.zone_id THEN 1 ELSE 0 END AS bit),
x.zone_avg_delivery_time
FROM dbo.Business b JOIN dbo.Zone z ON z.zone_id=b.zone_id CROSS JOIN dbo.Address a
OUTER APPLY(SELECT CAST(AVG(CAST(d.tracking_time AS decimal(10,2))) AS decimal(10,2)) AS zone_avg_delivery_time FROM dbo.Delivery d
JOIN dbo.SubOrder s ON s.suborder_id=d.suborder_id JOIN dbo.Business delivered_b ON delivered_b.business_id=s.business_id
WHERE delivered_b.zone_id=b.zone_id AND s.status='Delivered') x
WHERE a.address_id=@address_id AND b.status='Active'
AND EXISTS(SELECT 1 FROM dbo.Product p WHERE p.business_id=b.business_id AND p.is_available=1 AND p.category=@product_category)
ORDER BY CASE WHEN a.zone_id=b.zone_id THEN 1 ELSE 0 END DESC,
CASE WHEN x.zone_avg_delivery_time IS NULL THEN 1 ELSE 0 END,x.zone_avg_delivery_time,b.business_id;
RETURN;
END;
GO
CREATE FUNCTION dbo.Platform_Health_Snapshot()
RETURNS TABLE
AS RETURN (
SELECT
(SELECT COUNT(*) FROM dbo.Business WHERE status='Active') AS active_businesses,
(SELECT COUNT(*) FROM dbo.Rider r JOIN dbo.Users u ON u.user_id=r.rider_id WHERE r.is_available=1 AND u.account_status='Active') AS available_riders,
(SELECT COUNT(*) FROM dbo.Orders WHERE CAST(order_date AS date)=CAST(GETDATE() AS date)) AS orders_today,
(SELECT AVG(CAST(d.tracking_time AS decimal(10,2))) FROM dbo.Delivery d JOIN dbo.SubOrder s ON s.suborder_id=d.suborder_id
WHERE s.status='Delivered' AND CAST(d.delivered_at AS date)=CAST(GETDATE() AS date)) AS avg_delivery_time_today,
(SELECT COUNT(*) FROM dbo.Feedback WHERE rating<=2 AND CAST(feedback_date AS date)=CAST(GETDATE() AS date)) AS low_ratings_today
);
GO
