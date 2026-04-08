CREATE TABLE "AspNetUsers" (
    "Id" VARCHAR(450) PRIMARY KEY,
    "FirstName" VARCHAR(100) NOT NULL,
    "UserName" VARCHAR(256),
    "NormalizedUserName" VARCHAR(256) UNIQUE,
    "Email" VARCHAR(256),
    "NormalizedEmail" VARCHAR(256) UNIQUE,
    "EmailConfirmed" BOOLEAN NOT NULL DEFAULT FALSE,
    "PasswordHash" VARCHAR(MAX),
    "SecurityStamp" VARCHAR(MAX),
    "ConcurrencyStamp" VARCHAR(MAX),
    "PhoneNumber" VARCHAR(50),
    "PhoneNumberConfirmed" BOOLEAN NOT NULL DEFAULT FALSE,
    "TwoFactorEnabled" BOOLEAN NOT NULL DEFAULT FALSE,
    "LockoutEnd" TIMESTAMP WITH TIME ZONE,
    "LockoutEnabled" BOOLEAN NOT NULL DEFAULT FALSE,
    "AccessFailedCount" INTEGER NOT NULL DEFAULT 0
);

CREATE TABLE "Customers" (
    "Id" SERIAL PRIMARY KEY,
    "Name" VARCHAR(200) NOT NULL,
    "Address" VARCHAR(500) NOT NULL,
    "PhoneNumber" VARCHAR(50) NOT NULL,
    "Email" VARCHAR(256) NOT NULL UNIQUE,
    "CreatedAt" TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "UpdatedAt" TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "IsDeleted" BOOLEAN NOT NULL DEFAULT FALSE
);

CREATE INDEX "IX_Customers_Email" ON "Customers"("Email");
CREATE INDEX "IX_Customers_IsDeleted" ON "Customers"("IsDeleted");

CREATE TABLE "Invoices" (
    "Id" SERIAL PRIMARY KEY,
    "InvoiceNumber" VARCHAR(20) NOT NULL UNIQUE,
    "CustomerId" INTEGER NOT NULL,
    "CustomerName" VARCHAR(200) NOT NULL,
    "InvoiceDate" TIMESTAMP NOT NULL,
    "DueDate" TIMESTAMP NOT NULL,
    "Terms" INTEGER NOT NULL,
    "TotalAmount" DECIMAL(18,2) NOT NULL DEFAULT 0.00,
    "CreatedAt" TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "UpdatedAt" TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    "IsDeleted" BOOLEAN NOT NULL DEFAULT FALSE,
    CONSTRAINT "FK_Invoices_Customers" FOREIGN KEY ("CustomerId") REFERENCES "Customers"("Id") ON DELETE RESTRICT
);

CREATE INDEX "IX_Invoices_InvoiceNumber" ON "Invoices"("InvoiceNumber");
CREATE INDEX "IX_Invoices_CustomerId" ON "Invoices"("CustomerId");

CREATE TABLE "InvoiceLines" (
    "LineId" SERIAL PRIMARY KEY,
    "InvoiceId" INTEGER NOT NULL,
    "Description" VARCHAR(500) NOT NULL,
    "Quantity" DECIMAL(18,2) NOT NULL,
    "UnitPrice" DECIMAL(18,2) NOT NULL ,
    "LineTotal" DECIMAL(18,2) NOT NULL DEFAULT 0.00,
    CONSTRAINT "FK_InvoiceLines_Invoices" FOREIGN KEY ("InvoiceId") REFERENCES "Invoices"("Id") ON DELETE CASCADE
);

CREATE INDEX "IX_InvoiceLines_InvoiceId" ON "InvoiceLines"("InvoiceId");

CREATE SEQUENCE invoice_number_seq START WITH 1 INCREMENT BY 1;

CREATE OR REPLACE FUNCTION create_customer(
    p_name VARCHAR(200),
    p_address VARCHAR(500),
    p_phone_number VARCHAR(50),
    p_email VARCHAR(256)
)
RETURNS TABLE(
    id INTEGER,
    name VARCHAR(200),
    address VARCHAR(500),
    phone_number VARCHAR(50),
    email VARCHAR(256),
    created_at TIMESTAMP,
    updated_at TIMESTAMP,
    is_deleted BOOLEAN
) AS $$
BEGIN
    RETURN QUERY
    INSERT INTO "Customers" ("Name", "Address", "PhoneNumber", "Email", "CreatedAt", "UpdatedAt", "IsDeleted")
    VALUES (p_name, p_address, p_phone_number, p_email, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP, FALSE)
    RETURNING "Id", "Name", "Address", "PhoneNumber", "Email", "CreatedAt", "UpdatedAt", "IsDeleted";
END;
$$ LANGUAGE plpgsql;

CREATE OR REPLACE FUNCTION update_customer(
    p_id INTEGER,
    p_name VARCHAR(200),
    p_address VARCHAR(500),
    p_phone_number VARCHAR(50),
    p_email VARCHAR(256)
)
RETURNS TABLE(
    id INTEGER,
    name VARCHAR(200),
    address VARCHAR(500),
    phone_number VARCHAR(50),
    email VARCHAR(256),
    created_at TIMESTAMP,
    updated_at TIMESTAMP,
    is_deleted BOOLEAN
) AS $$
BEGIN
    RETURN QUERY
    UPDATE "Customers"
    SET 
        "Name" = p_name,
        "Address" = p_address,
        "PhoneNumber" = p_phone_number,
        "Email" = p_email,
        "UpdatedAt" = CURRENT_TIMESTAMP
    WHERE "Id" = p_id AND "IsDeleted" = FALSE
    RETURNING "Id", "Name", "Address", "PhoneNumber", "Email", "CreatedAt", "UpdatedAt", "IsDeleted";
END;
$$ LANGUAGE plpgsql;

CREATE OR REPLACE FUNCTION soft_delete_customer(p_id INTEGER)
RETURNS BOOLEAN AS $$
DECLARE
    rows_affected INTEGER;
BEGIN
    UPDATE "Customers"
    SET "IsDeleted" = TRUE, "UpdatedAt" = CURRENT_TIMESTAMP
    WHERE "Id" = p_id AND "IsDeleted" = FALSE;
    
    GET DIAGNOSTICS rows_affected = ROW_COUNT;
    RETURN rows_affected > 0;
END;
$$ LANGUAGE plpgsql;

CREATE OR REPLACE FUNCTION get_customers(
    p_search_keyword VARCHAR(500) DEFAULT NULL,
    p_sort_column VARCHAR(50) DEFAULT 'Id',
    p_sort_direction VARCHAR(4) DEFAULT 'ASC',
    p_page_number INTEGER DEFAULT 1,
    p_page_size INTEGER DEFAULT 10
)
RETURNS TABLE(
    id INTEGER,
    name VARCHAR(200),
    address VARCHAR(500),
    phone_number VARCHAR(50),
    email VARCHAR(256),
    created_at TIMESTAMP,
    updated_at TIMESTAMP,
    is_deleted BOOLEAN,
    total_count BIGINT
) AS $$
DECLARE
    offset_rows INTEGER;
    sql_query TEXT;
BEGIN
    offset_rows := (p_page_number - 1) * p_page_size;
    
    sql_query := FORMAT('
        WITH filtered_customers AS (
            SELECT 
                "Id",
                "Name",
                "Address",
                "PhoneNumber",
                "Email",
                "CreatedAt",
                "UpdatedAt",
                "IsDeleted",
                COUNT(*) OVER() AS total_count
            FROM "Customers"
            WHERE "IsDeleted" = FALSE
                AND (%L IS NULL OR 
                     "Name" ILIKE %L OR 
                     "Email" ILIKE %L OR 
                     "PhoneNumber" ILIKE %L)
        )
        SELECT * FROM filtered_customers
        ORDER BY 
            CASE WHEN %L = ''Id'' AND %L = ''ASC'' THEN "Id" END ASC,
            CASE WHEN %L = ''Id'' AND %L = ''DESC'' THEN "Id" END DESC,
            CASE WHEN %L = ''Name'' AND %L = ''ASC'' THEN "Name" END ASC,
            CASE WHEN %L = ''Name'' AND %L = ''DESC'' THEN "Name" END DESC,
            CASE WHEN %L = ''Email'' AND %L = ''ASC'' THEN "Email" END ASC,
            CASE WHEN %L = ''Email'' AND %L = ''DESC'' THEN "Email" END DESC
        OFFSET %L LIMIT %L',
        p_search_keyword,
        '%' || p_search_keyword || '%',
        '%' || p_search_keyword || '%',
        '%' || p_search_keyword || '%',
        p_sort_column, p_sort_direction,
        p_sort_column, p_sort_direction,
        p_sort_column, p_sort_direction,
        p_sort_column, p_sort_direction,
        p_sort_column, p_sort_direction,
        p_sort_column, p_sort_direction,
        offset_rows,
        p_page_size
    );
    
    RETURN QUERY EXECUTE sql_query;
END;
$$ LANGUAGE plpgsql;

CREATE OR REPLACE FUNCTION get_customer_by_id(p_id INTEGER)
RETURNS TABLE(
    id INTEGER,
    name VARCHAR(200),
    address VARCHAR(500),
    phone_number VARCHAR(50),
    email VARCHAR(256),
    created_at TIMESTAMP,
    updated_at TIMESTAMP,
    is_deleted BOOLEAN
) AS $$
BEGIN
    RETURN QUERY
    SELECT "Id", "Name", "Address", "PhoneNumber", "Email", "CreatedAt", "UpdatedAt", "IsDeleted"
    FROM "Customers"
    WHERE "Id" = p_id AND "IsDeleted" = FALSE;
END;
$$ LANGUAGE plpgsql;


CREATE OR REPLACE FUNCTION get_customers_dropdown()
RETURNS TABLE(
    id INTEGER,
    name VARCHAR(200)
) AS $$
BEGIN
    RETURN QUERY
    SELECT "Id", "Name"
    FROM "Customers"
    WHERE "IsDeleted" = FALSE
    ORDER BY "Name" ASC;
END;
$$ LANGUAGE plpgsql;

CREATE OR REPLACE FUNCTION generate_invoice_number()
RETURNS VARCHAR(20) AS $$
DECLARE
    next_number INTEGER;
    invoice_number VARCHAR(20);
BEGIN
    next_number := nextval('invoice_number_seq');
    invoice_number := 'INV-' || LPAD(next_number::TEXT, 4, '0');
    RETURN invoice_number;
END;
$$ LANGUAGE plpgsql;

CREATE OR REPLACE FUNCTION create_invoice(
    p_customer_id INTEGER,
    p_customer_name VARCHAR(200),
    p_invoice_date TIMESTAMP,
    p_terms INTEGER,
    p_lines JSONB
)
RETURNS TABLE(
    id INTEGER,
    invoice_number VARCHAR(20),
    customer_id INTEGER,
    customer_name VARCHAR(200),
    invoice_date TIMESTAMP,
    due_date TIMESTAMP,
    terms INTEGER,
    total_amount DECIMAL(18,2),
    created_at TIMESTAMP,
    updated_at TIMESTAMP,
    is_deleted BOOLEAN
) AS $$
DECLARE
    v_invoice_id INTEGER;
    v_invoice_number VARCHAR(20);
    v_due_date TIMESTAMP;
    v_total_amount DECIMAL(18,2);
    line_item JSONB;
BEGIN
    v_invoice_number := generate_invoice_number();
    
    v_due_date := p_invoice_date + (p_terms || ' days')::INTERVAL;
    
    SELECT COALESCE(SUM((line->>'Quantity')::DECIMAL * (line->>'UnitPrice')::DECIMAL), 0)
    INTO v_total_amount
    FROM jsonb_array_elements(p_lines) AS line;
    
    INSERT INTO "Invoices" (
        "InvoiceNumber", "CustomerId", "CustomerName", "InvoiceDate", 
        "DueDate", "Terms", "TotalAmount", "CreatedAt", "UpdatedAt", "IsDeleted"
    )
    VALUES (
        v_invoice_number, p_customer_id, p_customer_name, p_invoice_date,
        v_due_date, p_terms, v_total_amount, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP, FALSE
    )
    RETURNING "Id" INTO v_invoice_id;
    
    FOR line_item IN SELECT * FROM jsonb_array_elements(p_lines)
    LOOP
        INSERT INTO "InvoiceLines" ("InvoiceId", "Description", "Quantity", "UnitPrice", "LineTotal")
        VALUES (
            v_invoice_id,
            line_item->>'Description',
            (line_item->>'Quantity')::DECIMAL,
            (line_item->>'UnitPrice')::DECIMAL,
            (line_item->>'Quantity')::DECIMAL * (line_item->>'UnitPrice')::DECIMAL
        );
    END LOOP;
    
    RETURN QUERY
    SELECT "Id", "InvoiceNumber", "CustomerId", "CustomerName", "InvoiceDate", 
           "DueDate", "Terms", "TotalAmount", "CreatedAt", "UpdatedAt", "IsDeleted"
    FROM "Invoices"
    WHERE "Id" = v_invoice_id;
END;
$$ LANGUAGE plpgsql;

CREATE OR REPLACE FUNCTION update_invoice(
    p_id INTEGER,
    p_customer_id INTEGER,
    p_customer_name VARCHAR(200),
    p_invoice_date TIMESTAMP,
    p_terms INTEGER,
    p_lines JSONB
)
RETURNS TABLE(
    id INTEGER,
    invoice_number VARCHAR(20),
    customer_id INTEGER,
    customer_name VARCHAR(200),
    invoice_date TIMESTAMP,
    due_date TIMESTAMP,
    terms INTEGER,
    total_amount DECIMAL(18,2),
    created_at TIMESTAMP,
    updated_at TIMESTAMP,
    is_deleted BOOLEAN
) AS $$
DECLARE
    v_due_date TIMESTAMP;
    v_total_amount DECIMAL(18,2);
    line_item JSONB;
BEGIN
    v_due_date := p_invoice_date + (p_terms || ' days')::INTERVAL;
    
    SELECT COALESCE(SUM((line->>'Quantity')::DECIMAL * (line->>'UnitPrice')::DECIMAL), 0)
    INTO v_total_amount
    FROM jsonb_array_elements(p_lines) AS line;
    
    UPDATE "Invoices"
    SET 
        "CustomerId" = p_customer_id,
        "CustomerName" = p_customer_name,
        "InvoiceDate" = p_invoice_date,
        "DueDate" = v_due_date,
        "Terms" = p_terms,
        "TotalAmount" = v_total_amount,
        "UpdatedAt" = CURRENT_TIMESTAMP
    WHERE "Id" = p_id AND "IsDeleted" = FALSE;
    
    DELETE FROM "InvoiceLines" WHERE "InvoiceId" = p_id;
    
    FOR line_item IN SELECT * FROM jsonb_array_elements(p_lines)
    LOOP
        INSERT INTO "InvoiceLines" ("InvoiceId", "Description", "Quantity", "UnitPrice", "LineTotal")
        VALUES (
            p_id,
            line_item->>'Description',
            (line_item->>'Quantity')::DECIMAL,
            (line_item->>'UnitPrice')::DECIMAL,
            (line_item->>'Quantity')::DECIMAL * (line_item->>'UnitPrice')::DECIMAL
        );
    END LOOP;
    
    RETURN QUERY
    SELECT "Id", "InvoiceNumber", "CustomerId", "CustomerName", "InvoiceDate", 
           "DueDate", "Terms", "TotalAmount", "CreatedAt", "UpdatedAt", "IsDeleted"
    FROM "Invoices"
    WHERE "Id" = p_id;
END;
$$ LANGUAGE plpgsql;

CREATE OR REPLACE FUNCTION soft_delete_invoice(p_id INTEGER)
RETURNS BOOLEAN AS $$
DECLARE
    rows_affected INTEGER;
BEGIN
    UPDATE "Invoices"
    SET "IsDeleted" = TRUE, "UpdatedAt" = CURRENT_TIMESTAMP
    WHERE "Id" = p_id AND "IsDeleted" = FALSE;
    
    GET DIAGNOSTICS rows_affected = ROW_COUNT;
    RETURN rows_affected > 0;
END;
$$ LANGUAGE plpgsql;

CREATE OR REPLACE FUNCTION get_invoices(
    p_search_keyword VARCHAR(500) DEFAULT NULL,
    p_sort_column VARCHAR(50) DEFAULT 'Id',
    p_sort_direction VARCHAR(4) DEFAULT 'ASC',
    p_page_number INTEGER DEFAULT 1,
    p_page_size INTEGER DEFAULT 10
)
RETURNS TABLE(
    id INTEGER,
    invoice_number VARCHAR(20),
    customer_id INTEGER,
    customer_name VARCHAR(200),
    invoice_date TIMESTAMP,
    due_date TIMESTAMP,
    terms INTEGER,
    total_amount DECIMAL(18,2),
    created_at TIMESTAMP,
    updated_at TIMESTAMP,
    is_deleted BOOLEAN,
    total_count BIGINT
) AS $$
DECLARE
    offset_rows INTEGER;
    sql_query TEXT;
BEGIN
    offset_rows := (p_page_number - 1) * p_page_size;
    
    sql_query := FORMAT('
        WITH filtered_invoices AS (
            SELECT 
                "Id",
                "InvoiceNumber",
                "CustomerId",
                "CustomerName",
                "InvoiceDate",
                "DueDate",
                "Terms",
                "TotalAmount",
                "CreatedAt",
                "UpdatedAt",
                "IsDeleted",
                COUNT(*) OVER() AS total_count
            FROM "Invoices"
            WHERE "IsDeleted" = FALSE
                AND (%L IS NULL OR 
                     "InvoiceNumber" ILIKE %L OR 
                     "CustomerName" ILIKE %L)
        )
        SELECT * FROM filtered_invoices
        ORDER BY 
            CASE WHEN %L = ''Id'' AND %L = ''ASC'' THEN "Id" END ASC,
            CASE WHEN %L = ''Id'' AND %L = ''DESC'' THEN "Id" END DESC,
            CASE WHEN %L = ''InvoiceNumber'' AND %L = ''ASC'' THEN "InvoiceNumber" END ASC,
            CASE WHEN %L = ''InvoiceNumber'' AND %L = ''DESC'' THEN "InvoiceNumber" END DESC,
            CASE WHEN %L = ''CustomerName'' AND %L = ''ASC'' THEN "CustomerName" END ASC,
            CASE WHEN %L = ''CustomerName'' AND %L = ''DESC'' THEN "CustomerName" END DESC,
            CASE WHEN %L = ''InvoiceDate'' AND %L = ''ASC'' THEN "InvoiceDate" END ASC,
            CASE WHEN %L = ''InvoiceDate'' AND %L = ''DESC'' THEN "InvoiceDate" END DESC
        OFFSET %L LIMIT %L',
        p_search_keyword,
        '%' || p_search_keyword || '%',
        '%' || p_search_keyword || '%',
        p_sort_column, p_sort_direction,
        p_sort_column, p_sort_direction,
        p_sort_column, p_sort_direction,
        p_sort_column, p_sort_direction,
        p_sort_column, p_sort_direction,
        p_sort_column, p_sort_direction,
        p_sort_column, p_sort_direction,
        p_sort_column, p_sort_direction,
        offset_rows,
        p_page_size
    );
    
    RETURN QUERY EXECUTE sql_query;
END;
$$ LANGUAGE plpgsql;

CREATE OR REPLACE FUNCTION get_invoice_by_id(p_id INTEGER)
RETURNS TABLE(
    id INTEGER,
    invoice_number VARCHAR(20),
    customer_id INTEGER,
    customer_name VARCHAR(200),
    invoice_date TIMESTAMP,
    due_date TIMESTAMP,
    terms INTEGER,
    total_amount DECIMAL(18,2),
    created_at TIMESTAMP,
    updated_at TIMESTAMP,
    is_deleted BOOLEAN,
    lines JSONB
) AS $$
BEGIN
    RETURN QUERY
    SELECT 
        i."Id",
        i."InvoiceNumber",
        i."CustomerId",
        i."CustomerName",
        i."InvoiceDate",
        i."DueDate",
        i."Terms",
        i."TotalAmount",
        i."CreatedAt",
        i."UpdatedAt",
        i."IsDeleted",
        COALESCE(
            jsonb_agg(
                jsonb_build_object(
                    'LineId', il."LineId",
                    'InvoiceId', il."InvoiceId",
                    'Description', il."Description",
                    'Quantity', il."Quantity",
                    'UnitPrice', il."UnitPrice",
                    'LineTotal', il."LineTotal"
                )
            ) FILTER (WHERE il."LineId" IS NOT NULL),
            '[]'::JSONB
        ) AS lines
    FROM "Invoices" i
    LEFT JOIN "InvoiceLines" il ON i."Id" = il."InvoiceId"
    WHERE i."Id" = p_id AND i."IsDeleted" = FALSE
    GROUP BY i."Id", i."InvoiceNumber", i."CustomerId", i."CustomerName", 
             i."InvoiceDate", i."DueDate", i."Terms", i."TotalAmount", 
             i."CreatedAt", i."UpdatedAt", i."IsDeleted";
END;
$$ LANGUAGE plpgsql;


INSERT INTO "Customers" ("Name", "Address", "PhoneNumber", "Email", "CreatedAt", "UpdatedAt", "IsDeleted")
VALUES 
    ('Acme Corporation', '123 Main Street, New York, NY 10001', '(212) 555-0100', 'contact@acmecorp.com', CURRENT_TIMESTAMP, CURRENT_TIMESTAMP, FALSE),
    ('Global Tech Solutions', '456 Tech Avenue, San Francisco, CA 94102', '(415) 555-0200', 'info@globaltech.com', CURRENT_TIMESTAMP, CURRENT_TIMESTAMP, FALSE),
    ('Innovative Designs Inc', '789 Design Boulevard, Austin, TX 78701', '(512) 555-0300', 'hello@innovativedesigns.com', CURRENT_TIMESTAMP, CURRENT_TIMESTAMP, FALSE),
    ('Reliable Services LLC', '321 Service Road, Chicago, IL 60601', '(312) 555-0400', 'support@reliableservices.com', CURRENT_TIMESTAMP, CURRENT_TIMESTAMP, FALSE),
    ('Quality Products Co', '654 Product Lane, Seattle, WA 98101', '(206) 555-0500', 'sales@qualityproducts.com', CURRENT_TIMESTAMP, CURRENT_TIMESTAMP, FALSE);

-- Add first invoice
DO $$
DECLARE
    line_items JSONB;
BEGIN
    line_items := '[
        {"Description": "Professional Consulting Services - Q1", "Quantity": 40, "UnitPrice": 150.00},
        {"Description": "Technical Documentation", "Quantity": 1, "UnitPrice": 500.00},
        {"Description": "Software License (Annual)", "Quantity": 5, "UnitPrice": 299.99}
    ]'::JSONB;
    
    PERFORM create_invoice(1, 'Acme Corporation', '2026-01-15'::TIMESTAMP, 30, line_items);
END $$;

-- Add second invoice
DO $$
DECLARE
    line_items JSONB;
BEGIN
    line_items := '[
        {"Description": "Web Development Services", "Quantity": 80, "UnitPrice": 125.00},
        {"Description": "Hosting Services (1 Year)", "Quantity": 1, "UnitPrice": 1200.00},
        {"Description": "SSL Certificate", "Quantity": 1, "UnitPrice": 99.00}
    ]'::JSONB;
    
    PERFORM create_invoice(2, 'Global Tech Solutions', '2026-01-20'::TIMESTAMP, 45, line_items);
END $$;

-- Add third invoice
DO $$
DECLARE
    line_items JSONB;
BEGIN
    line_items := '[
        {"Description": "UI/UX Design Package", "Quantity": 1, "UnitPrice": 5000.00},
        {"Description": "Brand Identity Kit", "Quantity": 1, "UnitPrice": 2500.00},
        {"Description": "Revisions (Additional Hours)", "Quantity": 10, "UnitPrice": 150.00}
    ]'::JSONB;
    
    PERFORM create_invoice(3, 'Innovative Designs Inc', '2026-02-01'::TIMESTAMP, 15, line_items);
END $$;

-- Add fourth invoice
DO $$
DECLARE
    line_items JSONB;
BEGIN
    line_items := '[
        {"Description": "Monthly Maintenance Contract", "Quantity": 12, "UnitPrice": 450.00},
        {"Description": "Emergency Support Hours", "Quantity": 5, "UnitPrice": 200.00},
        {"Description": "Parts and Materials", "Quantity": 1, "UnitPrice": 850.00}
    ]'::JSONB;
    
    PERFORM create_invoice(4, 'Reliable Services LLC', '2026-02-10'::TIMESTAMP, 60, line_items);
END $$;

-- Add fifth invoice
DO $$
DECLARE
    line_items JSONB;
BEGIN
    line_items := '[
        {"Description": "Premium Widget Model X-100", "Quantity": 50, "UnitPrice": 89.99},
        {"Description": "Standard Widget Model S-200", "Quantity": 100, "UnitPrice": 49.99},
        {"Description": "Shipping and Handling", "Quantity": 1, "UnitPrice": 250.00},
        {"Description": "Extended Warranty (3 Years)", "Quantity": 150, "UnitPrice": 15.00}
    ]'::JSONB;
    
    PERFORM create_invoice(5, 'Quality Products Co', '2026-02-15'::TIMESTAMP, 30, line_items);
END $$;
