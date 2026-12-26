-- Moves data from the database of the original ProMaSy (Java, schema "promasy") to the new one (schema "PromasyCore").
--
-- How to run:
--   1. Set DefaultOrganizationSeed:EnableSeedDefaults to false and start the API once against an empty database: it creates
--      the schema and the roles. Stop the API. Keep the seed disabled, otherwise it adds an organization with a default
--      administrator on the next start.
--   2. Restore the schema "promasy" of the original database into the same database.
--   3. Run: psql -v ON_ERROR_STOP=1 -d <database> -f migration.sql
--   4. Read the notices: they list skipped and changed records. The schema "promasy" is only read and can be dropped later.
--
-- Everything runs in one transaction: if a check fails, nothing is changed.

BEGIN;

-- CHECKS BEFORE MIGRATION

DO
$$
DECLARE
    table_name text;
    has_rows   boolean;
    row_count  integer;
BEGIN
    IF to_regclass('promasy.bids') IS NULL THEN
        RAISE EXCEPTION 'Schema "promasy" with the original data is not found in this database';
    END IF;

    IF to_regclass('"PromasyCore"."Orders"') IS NULL THEN
        RAISE EXCEPTION 'Schema "PromasyCore" is not found: start the API once to create it';
    END IF;

    SELECT COUNT(DISTINCT "Name") INTO row_count FROM "PromasyCore"."Roles" WHERE "Name" BETWEEN 1 AND 10;
    IF row_count <> 10 THEN
        RAISE EXCEPTION 'Expected 10 roles, found %: start the API once to create them', row_count;
    END IF;

    FOREACH table_name IN ARRAY ARRAY ['Addresses', 'Cpvs', 'Departments', 'EmployeeRoles', 'Employees', 'FinanceSources',
        'FinanceSubDepartments', 'Manufacturers', 'OrderGroups', 'OrderStatuses', 'Orders', 'Organizations',
        'ReasonForSupplierChoice', 'RefreshTokens', 'SubDepartments', 'Suppliers', 'Units']
        LOOP
            EXECUTE format('SELECT EXISTS (SELECT 1 FROM "PromasyCore".%I)', table_name) INTO has_rows;
            IF has_rows THEN
                RAISE EXCEPTION 'Table "%" is not empty', table_name
                    USING HINT = 'Migrate to a new database, created with DefaultOrganizationSeed:EnableSeedDefaults = false';
            END IF;
        END LOOP;

    -- budgets without a source or a sub-department are garbage of the original application and are not migrated
    SELECT COUNT(*)
    INTO row_count
    FROM promasy.bids B
             LEFT JOIN promasy.finance_dep FD ON FD.id = B.finance_dep_id
    WHERE B.active
      AND (FD.finance_id IS NULL OR FD.subdep_id IS NULL);
    IF row_count > 0 THEN
        RAISE EXCEPTION '% active bids use a budget without a finance source or a sub-department', row_count;
    END IF;
END;
$$;

-- ADD MIGRATION COLUMNS
ALTER TABLE "PromasyCore"."Addresses"
    ADD COLUMN OldId BIGINT;

ALTER TABLE "PromasyCore"."Units"
    ADD COLUMN OldId BIGINT;

ALTER TABLE "PromasyCore"."Orders"
    ADD COLUMN OldId BIGINT;

ALTER TABLE "PromasyCore"."OrderStatuses"
    ADD COLUMN OldId BIGINT;

ALTER TABLE "PromasyCore"."Departments"
    ADD COLUMN OldId BIGINT;

ALTER TABLE "PromasyCore"."Employees"
    ADD COLUMN OldId BIGINT;

ALTER TABLE "PromasyCore"."FinanceSubDepartments"
    ADD COLUMN OldId BIGINT;

ALTER TABLE "PromasyCore"."FinanceSources"
    ADD COLUMN OldId BIGINT;

ALTER TABLE "PromasyCore"."Organizations"
    ADD COLUMN OldId BIGINT;

ALTER TABLE "PromasyCore"."Manufacturers"
    ADD COLUMN OldId BIGINT;

ALTER TABLE "PromasyCore"."ReasonForSupplierChoice"
    ADD COLUMN OldId BIGINT;

ALTER TABLE "PromasyCore"."SubDepartments"
    ADD COLUMN OldId BIGINT;

ALTER TABLE "PromasyCore"."Suppliers"
    ADD COLUMN OldId BIGINT;

-- MIGRATION

INSERT INTO "PromasyCore"."Cpvs" ("Code", "DescriptionEnglish", "DescriptionUkrainian", "Level", "IsTerminal")
SELECT cpv_code, cpv_eng, cpv_ukr, cpv_level, terminal
FROM promasy.cpv
ORDER BY cpv_code;

-- a code of level N has N + 1 significant digits; some codes skip a level, their parent is the nearest existing one
UPDATE "PromasyCore"."Cpvs" CU
SET "ParentId" = SQ.ParentId
FROM (SELECT DISTINCT ON (C."Id") C."Id" AS Id, CP."Id" AS ParentId
      FROM "PromasyCore"."Cpvs" C
               CROSS JOIN LATERAL generate_series(1, C."Level" - 1) AS L(ParentLevel)
               JOIN "PromasyCore"."Cpvs" CP
                    ON CP."Level" = L.ParentLevel
                        AND left(CP."Code", 8) = rpad(left(C."Code", L.ParentLevel + 1), 8, '0')
      ORDER BY C."Id", CP."Level" DESC) AS SQ
WHERE CU."Id" = SQ.Id;

CREATE FUNCTION pg_temp.FN_CityTypeConverter(value text) RETURNS integer
AS
$$
BEGIN
    CASE value
        WHEN 'CITY'
            THEN RETURN 1;
        WHEN 'URBAN_VILLAGE'
            THEN RETURN 2;
        WHEN 'SETTLEMENT'
            THEN RETURN 3;
        WHEN 'VILLAGE'
            THEN RETURN 4;
        ELSE RAISE EXCEPTION 'Unknown city type: %', COALESCE(value, 'NULL');
        END CASE;
END;
$$ LANGUAGE plpgsql;

CREATE FUNCTION pg_temp.FN_StreetTypeConverter(value text) RETURNS integer
AS
$$
BEGIN
    CASE value
        WHEN 'STREET'
            THEN RETURN 1;
        WHEN 'AVENUE'
            THEN RETURN 2;
        WHEN 'QUAY'
            THEN RETURN 3;
        WHEN 'BOULEVARD'
            THEN RETURN 4;
        WHEN 'ALLEY'
            THEN RETURN 5;
        WHEN 'BLIND_ALLEY'
            THEN RETURN 6;
        WHEN 'DESCENT'
            THEN RETURN 7;
        WHEN 'HIGHWAY'
            THEN RETURN 8;
        WHEN 'SQUARE'
            THEN RETURN 9;
        WHEN 'LANE'
            THEN RETURN 10;
        WHEN 'LINE'
            THEN RETURN 11;
        WHEN 'BACK_ALLEY'
            THEN RETURN 12;
        WHEN 'ENTRY'
            THEN RETURN 13;
        WHEN 'ENTRY2'
            THEN RETURN 14;
        WHEN 'PASSAGE'
            THEN RETURN 15;
        WHEN 'CROSSING'
            THEN RETURN 16;
        WHEN 'GLADE'
            THEN RETURN 17;
        WHEN 'SQUARE2'
            THEN RETURN 18;
        WHEN 'MICRODISTRICT'
            THEN RETURN 19;
        ELSE RAISE EXCEPTION 'Unknown street type: %', COALESCE(value, 'NULL');
        END CASE;
END;
$$ LANGUAGE plpgsql;

-- creators and modifiers are set after the migration of employees
INSERT INTO "PromasyCore"."Addresses" ("CreatedDate", "ModifiedDate", "Deleted", OldId, "BuildingNumber", "City", "CityType",
    "InternalNumber", "Country", "PostalCode", "Region", "Street", "StreetType", "CreatorId")
SELECT A.created_date AT TIME ZONE 'Europe/Kiev',
       A.modified_date AT TIME ZONE 'Europe/Kiev',
       A.active IS NOT TRUE,
       A.id,
       TRIM(A.building_number),
       TRIM(A.city),
       pg_temp.FN_CityTypeConverter(A.citytype),
       NULLIF(TRIM(A.corpus_number), ''),
       TRIM(A.country),
       TRIM(A.postal_code),
       TRIM(A.region),
       TRIM(A.street),
       pg_temp.FN_StreetTypeConverter(A.streettype),
       0
FROM promasy.addresses A
ORDER BY A.id;

-- EDRPOU has 8 digits, the original application stored it as a number without leading zeros
INSERT INTO "PromasyCore"."Organizations" ("CreatedDate", "ModifiedDate", "Deleted", OldId, "Name", "Email", "Edrpou",
    "FaxNumber", "PhoneNumber", "AddressId", "CreatorId")
SELECT I.created_date AT TIME ZONE 'Europe/Kiev',
       I.modified_date AT TIME ZONE 'Europe/Kiev',
       I.active IS NOT TRUE,
       I.id,
       TRIM(I.inst_name),
       LOWER(TRIM(I.email)),
       LPAD(I.edrpou::text, GREATEST(LENGTH(I.edrpou::text), 8), '0'),
       NULLIF(TRANSLATE(I.fax_number, '+- ()', ''), ''),
       TRANSLATE(I.phone_number, '+- ()', ''),
       AD."Id",
       0
FROM promasy.institutes I
         JOIN "PromasyCore"."Addresses" AD ON AD.OldId = I.address_id
ORDER BY I.id;

INSERT INTO "PromasyCore"."Departments" ("CreatedDate", "ModifiedDate", "Deleted", OldId, "Name", "OrganizationId",
    "CreatorId")
SELECT D.created_date AT TIME ZONE 'Europe/Kiev',
       D.modified_date AT TIME ZONE 'Europe/Kiev',
       D.active IS NOT TRUE,
       D.id,
       TRIM(D.dep_name),
       O."Id",
       0
FROM promasy.departments D
         JOIN "PromasyCore"."Organizations" O ON O.OldId = D.inst_id
ORDER BY D.id;

INSERT INTO "PromasyCore"."SubDepartments" ("CreatedDate", "ModifiedDate", "Deleted", OldId, "Name", "DepartmentId",
    "CreatorId", "OrganizationId")
SELECT S.created_date AT TIME ZONE 'Europe/Kiev',
       S.modified_date AT TIME ZONE 'Europe/Kiev',
       S.active IS NOT TRUE,
       S.id,
       TRIM(S.subdep_name),
       D."Id",
       0,
       D."OrganizationId"
FROM promasy.subdepartments S
         JOIN "PromasyCore"."Departments" D ON D.OldId = S.dep_id
ORDER BY S.id;

-- the new application ignores the case of the user name, so names which differ only by case are duplicates:
-- the last changed active account keeps the name, the others get their original id as a suffix. The names must be unique
-- already here because of the index
INSERT INTO "PromasyCore"."Employees" ("CreatedDate", "ModifiedDate", "Deleted", OldId, "FirstName", "MiddleName",
    "LastName", "PrimaryPhone", "ReservePhone", "SubDepartmentId", "UserName", "Email", "CreatorId", "Password", "Salt",
    "OrganizationId")
SELECT E.created_date AT TIME ZONE 'Europe/Kiev',
       E.modified_date AT TIME ZONE 'Europe/Kiev',
       E.active IS NOT TRUE,
       E.id,
       TRIM(E.emp_fname),
       NULLIF(TRIM(E.emp_mname), ''),
       TRIM(E.emp_lname),
       TRANSLATE(E.phone_main, '+- ()', ''),
       NULLIF(TRANSLATE(E.phone_reserve, '+- ()', ''), ''),
       SD."Id",
       LOWER(TRIM(E.login)) || CASE
           WHEN row_number() OVER (PARTITION BY LOWER(TRIM(E.login))
               ORDER BY E.active IS NOT TRUE, COALESCE(E.modified_date, E.created_date) DESC, E.id DESC) > 1
               THEN '.' || E.id
           ELSE '' END,
       LOWER(TRIM(E.email)),
       0,
       E.password,
       E.salt,
       SD."OrganizationId"
FROM promasy.employees E
         JOIN "PromasyCore"."SubDepartments" SD ON SD.OldId = E.subdep_id
ORDER BY E.id;

DO
$$
DECLARE
    duplicate record;
BEGIN
    FOR duplicate IN
        SELECT E.OldId, E."UserName" AS NewName, LOWER(TRIM(O.login)) AS OldName
        FROM "PromasyCore"."Employees" E
                 JOIN promasy.employees O ON O.id = E.OldId
        WHERE E."UserName" <> LOWER(TRIM(O.login))
        ORDER BY E.OldId
        LOOP
            RAISE NOTICE 'Duplicate user name "%": the account with the original id % is renamed to "%"',
                duplicate.OldName, duplicate.OldId, duplicate.NewName;
        END LOOP;
END;
$$;

CREATE FUNCTION pg_temp.FN_EmployeeId(old_id bigint) RETURNS integer
AS
$$
SELECT "Id" FROM "PromasyCore"."Employees" WHERE OldId = old_id;
$$ LANGUAGE sql STABLE;

-- the first administrator has no creator; records without a creator are assigned to this administrator
CREATE FUNCTION pg_temp.FN_CreatorId(old_id bigint) RETURNS integer
AS
$$
SELECT COALESCE(pg_temp.FN_EmployeeId(old_id),
                (SELECT pg_temp.FN_EmployeeId(E.id)
                 FROM promasy.employees E
                 WHERE E.id = 1
                    OR (E.role = 'ADMIN' AND E.active)
                 ORDER BY E.id = 1 DESC, E.id
                 LIMIT 1));
$$ LANGUAGE sql STABLE;

UPDATE "PromasyCore"."Addresses" N
SET "CreatorId"  = pg_temp.FN_CreatorId(O.created_by),
    "ModifierId" = pg_temp.FN_EmployeeId(O.modified_by)
FROM promasy.addresses O
WHERE O.id = N.OldId;

UPDATE "PromasyCore"."Organizations" N
SET "CreatorId"  = pg_temp.FN_CreatorId(O.created_by),
    "ModifierId" = pg_temp.FN_EmployeeId(O.modified_by)
FROM promasy.institutes O
WHERE O.id = N.OldId;

UPDATE "PromasyCore"."Departments" N
SET "CreatorId"  = pg_temp.FN_CreatorId(O.created_by),
    "ModifierId" = pg_temp.FN_EmployeeId(O.modified_by)
FROM promasy.departments O
WHERE O.id = N.OldId;

UPDATE "PromasyCore"."SubDepartments" N
SET "CreatorId"  = pg_temp.FN_CreatorId(O.created_by),
    "ModifierId" = pg_temp.FN_EmployeeId(O.modified_by)
FROM promasy.subdepartments O
WHERE O.id = N.OldId;

UPDATE "PromasyCore"."Employees" N
SET "CreatorId"  = pg_temp.FN_CreatorId(O.created_by),
    "ModifierId" = pg_temp.FN_EmployeeId(O.modified_by)
FROM promasy.employees O
WHERE O.id = N.OldId;

CREATE FUNCTION pg_temp.FN_RoleConverter(value text) RETURNS integer
AS
$$
BEGIN
    CASE value
        WHEN 'ADMIN'
            THEN RETURN 1;
        WHEN 'DIRECTOR'
            THEN RETURN 2;
        WHEN 'DEPUTY_DIRECTOR'
            THEN RETURN 3;
        WHEN 'HEAD_OF_TENDER_COMMITTEE'
            THEN RETURN 4;
        WHEN 'SECRETARY_OF_TENDER_COMMITTEE'
            THEN RETURN 5;
        WHEN 'ACCOUNTANT'
            THEN RETURN 6;
        WHEN 'ECONOMIST'
            THEN RETURN 7;
        WHEN 'HEAD_OF_DEPARTMENT'
            THEN RETURN 8;
        WHEN 'PERSONALLY_LIABLE_EMPLOYEE'
            THEN RETURN 9;
        WHEN 'USER'
            THEN RETURN 10;
        ELSE RAISE EXCEPTION 'Unknown role: %', COALESCE(value, 'NULL');
        END CASE;
END;
$$ LANGUAGE plpgsql;

INSERT INTO "PromasyCore"."EmployeeRoles" ("EmployeesId", "RolesId")
SELECT EN."Id", R."Id"
FROM "PromasyCore"."Employees" EN
         JOIN promasy.employees EO ON EO.id = EN.OldId
         JOIN "PromasyCore"."Roles" R ON R."Name" = pg_temp.FN_RoleConverter(EO.role);

INSERT INTO "PromasyCore"."Units" ("Name", "CreatedDate", "ModifiedDate", "Deleted", "CreatorId", "ModifierId", OldId,
    "OrganizationId")
SELECT TRIM(A.amount_unit_desc),
       A.created_date AT TIME ZONE 'Europe/Kiev',
       A.modified_date AT TIME ZONE 'Europe/Kiev',
       A.active IS NOT TRUE,
       CR."Id",
       pg_temp.FN_EmployeeId(A.modified_by),
       A.id,
       CR."OrganizationId"
FROM promasy.amount_units A
         JOIN "PromasyCore"."Employees" CR ON CR."Id" = pg_temp.FN_CreatorId(A.created_by)
ORDER BY A.id;

INSERT INTO "PromasyCore"."Manufacturers" ("Name", "CreatedDate", "ModifiedDate", "Deleted", "CreatorId", "ModifierId", OldId,
    "OrganizationId")
SELECT TRIM(P.brand_name),
       P.created_date AT TIME ZONE 'Europe/Kiev',
       P.modified_date AT TIME ZONE 'Europe/Kiev',
       P.active IS NOT TRUE,
       CR."Id",
       pg_temp.FN_EmployeeId(P.modified_by),
       P.id,
       CR."OrganizationId"
FROM promasy.producers P
         JOIN "PromasyCore"."Employees" CR ON CR."Id" = pg_temp.FN_CreatorId(P.created_by)
ORDER BY P.id;

INSERT INTO "PromasyCore"."Suppliers" ("Name", "Comment", "Phone", "CreatedDate", "ModifiedDate", "Deleted", "CreatorId",
    "ModifierId", OldId, "OrganizationId")
SELECT TRIM(S.supplier_name),
       NULLIF(TRIM(S.supplier_comments), ''),
       NULLIF(TRANSLATE(S.supplier_tel, '- ()', ''), ''),
       S.created_date AT TIME ZONE 'Europe/Kiev',
       S.modified_date AT TIME ZONE 'Europe/Kiev',
       S.active IS NOT TRUE,
       CR."Id",
       pg_temp.FN_EmployeeId(S.modified_by),
       S.id,
       CR."OrganizationId"
FROM promasy.suppliers S
         JOIN "PromasyCore"."Employees" CR ON CR."Id" = pg_temp.FN_CreatorId(S.created_by)
ORDER BY S.id;

INSERT INTO "PromasyCore"."ReasonForSupplierChoice" ("Name", "CreatedDate", "ModifiedDate", "Deleted", "CreatorId", "ModifierId", OldId,
    "OrganizationId")
SELECT TRIM(R.reason_name),
       R.created_date AT TIME ZONE 'Europe/Kiev',
       R.modified_date AT TIME ZONE 'Europe/Kiev',
       R.active IS NOT TRUE,
       CR."Id",
       pg_temp.FN_EmployeeId(R.modified_by),
       R.id,
       CR."OrganizationId"
FROM promasy.reasons_for_suppl R
         JOIN "PromasyCore"."Employees" CR ON CR."Id" = pg_temp.FN_CreatorId(R.created_by)
ORDER BY R.id;

CREATE FUNCTION pg_temp.FN_FundTypeConverter(value text) RETURNS integer
AS
$$
BEGIN
    CASE value
        WHEN 'COMMON_FUND'
            THEN RETURN 1;
        WHEN 'SPECIAL_FUND'
            THEN RETURN 2;
        ELSE RAISE EXCEPTION 'Unknown fund type: %', COALESCE(value, 'NULL');
        END CASE;
END;
$$ LANGUAGE plpgsql;

INSERT INTO "PromasyCore"."FinanceSources" ("Name", "Number", "FundType", "Kpkvk", "Start", "End", "TotalEquipment",
    "TotalMaterials", "TotalServices", "CreatedDate", "ModifiedDate", "Deleted", "CreatorId", "ModifierId", OldId,
    "OrganizationId")
SELECT TRIM(F.name),
       TRIM(F.number),
       pg_temp.FN_FundTypeConverter(F.fundtype),
       F.kpkvk::text,
       F.starts_on,
       F.due_to,
       COALESCE(F.total_equpment, 0),
       COALESCE(F.total_materials, 0),
       COALESCE(F.total_services, 0),
       F.created_date AT TIME ZONE 'Europe/Kiev',
       F.modified_date AT TIME ZONE 'Europe/Kiev',
       F.active IS NOT TRUE,
       CR."Id",
       pg_temp.FN_EmployeeId(F.modified_by),
       F.id,
       CR."OrganizationId"
FROM promasy.finances F
         JOIN "PromasyCore"."Employees" CR ON CR."Id" = pg_temp.FN_CreatorId(F.created_by)
ORDER BY F.id;

-- inner joins skip budgets without a source or a sub-department
INSERT INTO "PromasyCore"."FinanceSubDepartments" ("TotalEquipment", "TotalMaterials", "TotalServices", "FinanceSourceId",
    "SubDepartmentId", "CreatedDate", "ModifiedDate", "Deleted", "CreatorId", "ModifierId", OldId)
SELECT COALESCE(FD.total_eqipment, 0),
       COALESCE(FD.total_materials, 0),
       COALESCE(FD.total_services, 0),
       F."Id",
       SD."Id",
       COALESCE(FD.created_date AT TIME ZONE 'Europe/Kiev', F."CreatedDate"),
       FD.modified_date AT TIME ZONE 'Europe/Kiev',
       FD.active IS NOT TRUE,
       pg_temp.FN_CreatorId(FD.created_by),
       pg_temp.FN_EmployeeId(FD.modified_by),
       FD.id
FROM promasy.finance_dep FD
         JOIN "PromasyCore"."FinanceSources" F ON F.OldId = FD.finance_id
         JOIN "PromasyCore"."SubDepartments" SD ON SD.OldId = FD.subdep_id
ORDER BY FD.id;

CREATE FUNCTION pg_temp.FN_BidTypeConverter(value text) RETURNS integer
AS
$$
BEGIN
    CASE value
        WHEN 'MATERIALS'
            THEN RETURN 1;
        WHEN 'EQUIPMENT'
            THEN RETURN 2;
        WHEN 'SERVICES'
            THEN RETURN 3;
        ELSE RAISE EXCEPTION 'Unknown bid type: %', COALESCE(value, 'NULL');
        END CASE;
END;
$$ LANGUAGE plpgsql;

-- the original application stored KEKV only if it was different from the default one of the bid type
CREATE FUNCTION pg_temp.FN_DefaultKekv(bid_type text) RETURNS text
AS
$$
SELECT CASE bid_type WHEN 'MATERIALS' THEN '2210' WHEN 'EQUIPMENT' THEN '3210' WHEN 'SERVICES' THEN '2240' END;
$$ LANGUAGE sql IMMUTABLE;

-- manufacturer, supplier and reason are optional: an empty value means "any"
INSERT INTO "PromasyCore"."Orders" ("Amount", "Description", "CatNum", "OnePrice", "Type", "Kekv", "ProcurementStartDate",
    "UnitId", "CpvId", "FinanceSubDepartmentId", "ManufacturerId", "ReasonId", "SupplierId", "CreatedDate", "ModifiedDate",
    "Deleted", "CreatorId", "ModifierId", OldId, "OrganizationId")
SELECT B.amount,
       TRIM(B.bid_desc),
       NULLIF(TRIM(B.cat_num), ''),
       B.one_price,
       pg_temp.FN_BidTypeConverter(B.type),
       COALESCE(B.kekv::text, pg_temp.FN_DefaultKekv(B.type)),
       B.proc_start_date,
       U."Id",
       CPV."Id",
       FD."Id",
       M."Id",
       R."Id",
       S."Id",
       B.created_date AT TIME ZONE 'Europe/Kiev',
       B.modified_date AT TIME ZONE 'Europe/Kiev',
       B.active IS NOT TRUE,
       pg_temp.FN_CreatorId(B.created_by),
       pg_temp.FN_EmployeeId(B.modified_by),
       B.id,
       SD."OrganizationId"
FROM promasy.bids B
         JOIN "PromasyCore"."Units" U ON U.OldId = B.am_unit_id
         JOIN "PromasyCore"."Cpvs" CPV ON CPV."Code" = B.cpv_code
         JOIN "PromasyCore"."FinanceSubDepartments" FD ON FD.OldId = B.finance_dep_id
         JOIN "PromasyCore"."SubDepartments" SD ON SD."Id" = FD."SubDepartmentId"
         LEFT JOIN "PromasyCore"."Manufacturers" M ON M.OldId = B.producer_id
         LEFT JOIN "PromasyCore"."ReasonForSupplierChoice" R ON R.OldId = B.reason_id
         LEFT JOIN "PromasyCore"."Suppliers" S ON S.OldId = B.supplier_id
ORDER BY B.id;

-- The original application showed deleted records in active bids, the new one hides them together with the order.
-- Such orders are moved to an active record with the same name; if there is none, one of the deleted records with this name
-- is restored and gets all these orders.
DO
$$
DECLARE
    reference text[];
    row_count integer;
BEGIN
    FOREACH reference SLICE 1 IN ARRAY ARRAY [['Units', 'UnitId'], ['Manufacturers', 'ManufacturerId'],
        ['Suppliers', 'SupplierId'], ['ReasonForSupplierChoice', 'ReasonId']]
        LOOP
            EXECUTE format('UPDATE "PromasyCore"."Orders" O
                SET %2$I = SQ.NewId
                FROM (SELECT DISTINCT ON (D."Id") D."Id" AS Id, A."Id" AS NewId
                      FROM "PromasyCore".%1$I D
                               JOIN "PromasyCore".%1$I A
                                    ON LOWER(A."Name") = LOWER(D."Name") AND A."OrganizationId" = D."OrganizationId"
                      WHERE D."Deleted"
                        AND (NOT A."Deleted"
                          OR EXISTS (SELECT 1 FROM "PromasyCore"."Orders" X WHERE X.%2$I = A."Id" AND NOT X."Deleted"))
                      ORDER BY D."Id", A."Deleted", A."Id") SQ
                WHERE O.%2$I = SQ.Id AND SQ.NewId <> SQ.Id AND NOT O."Deleted"', reference[1], reference[2]);
            GET DIAGNOSTICS row_count = ROW_COUNT;
            IF row_count > 0 THEN
                RAISE NOTICE '%: % active orders are moved from deleted records to other ones with the same name',
                    reference[1], row_count;
            END IF;

            EXECUTE format('UPDATE "PromasyCore".%1$I D
                SET "Deleted" = FALSE
                WHERE D."Deleted"
                  AND EXISTS (SELECT 1 FROM "PromasyCore"."Orders" O WHERE O.%2$I = D."Id" AND NOT O."Deleted")',
                           reference[1], reference[2]);
            GET DIAGNOSTICS row_count = ROW_COUNT;
            IF row_count > 0 THEN
                RAISE NOTICE '%: % deleted records are restored, active orders use them', reference[1], row_count;
            END IF;
        END LOOP;
END;
$$;

-- The new application allows one budget for a source and a sub-department. Active duplicates are merged into the first one:
-- it gets their amounts and orders, the others become deleted.
DO
$$
DECLARE
    duplicate record;
    row_count integer;
BEGIN
    FOR duplicate IN
        SELECT MIN("Id")                                      AS KeptId,
               array_agg("Id")                                AS Ids,
               string_agg(OldId::text, ', ' ORDER BY "Id")    AS OldIds,
               SUM("TotalEquipment")                          AS TotalEquipment,
               SUM("TotalMaterials")                          AS TotalMaterials,
               SUM("TotalServices")                           AS TotalServices
        FROM "PromasyCore"."FinanceSubDepartments"
        WHERE NOT "Deleted"
        GROUP BY "FinanceSourceId", "SubDepartmentId"
        HAVING COUNT(*) > 1
        ORDER BY 1
        LOOP
            UPDATE "PromasyCore"."FinanceSubDepartments"
            SET "TotalEquipment" = duplicate.TotalEquipment,
                "TotalMaterials" = duplicate.TotalMaterials,
                "TotalServices"  = duplicate.TotalServices
            WHERE "Id" = duplicate.KeptId;

            UPDATE "PromasyCore"."Orders"
            SET "FinanceSubDepartmentId" = duplicate.KeptId
            WHERE "FinanceSubDepartmentId" = ANY (duplicate.Ids)
              AND "FinanceSubDepartmentId" <> duplicate.KeptId;
            GET DIAGNOSTICS row_count = ROW_COUNT;

            UPDATE "PromasyCore"."FinanceSubDepartments"
            SET "Deleted" = TRUE
            WHERE "Id" = ANY (duplicate.Ids)
              AND "Id" <> duplicate.KeptId;

            RAISE NOTICE 'FinanceSubDepartments: budgets with the original ids % are merged into the first one, % orders are moved',
                duplicate.OldIds, row_count;
        END LOOP;

    -- active orders of deleted budgets: the same rule as for the references above
    UPDATE "PromasyCore"."Orders" O
    SET "FinanceSubDepartmentId" = SQ.NewId
    FROM (SELECT DISTINCT ON (D."Id") D."Id" AS Id, A."Id" AS NewId
          FROM "PromasyCore"."FinanceSubDepartments" D
                   JOIN "PromasyCore"."FinanceSubDepartments" A
                        ON A."FinanceSourceId" = D."FinanceSourceId" AND A."SubDepartmentId" = D."SubDepartmentId"
          WHERE D."Deleted"
            AND (NOT A."Deleted"
              OR EXISTS (SELECT 1 FROM "PromasyCore"."Orders" X
                         WHERE X."FinanceSubDepartmentId" = A."Id" AND NOT X."Deleted"))
          ORDER BY D."Id", A."Deleted", A."Id") SQ
    WHERE O."FinanceSubDepartmentId" = SQ.Id
      AND SQ.NewId <> SQ.Id
      AND NOT O."Deleted";
    GET DIAGNOSTICS row_count = ROW_COUNT;
    IF row_count > 0 THEN
        RAISE NOTICE 'FinanceSubDepartments: % active orders are moved from deleted budgets to other ones of the same source and sub-department',
            row_count;
    END IF;

    UPDATE "PromasyCore"."FinanceSubDepartments" D
    SET "Deleted" = FALSE
    WHERE D."Deleted"
      AND EXISTS (SELECT 1 FROM "PromasyCore"."Orders" O WHERE O."FinanceSubDepartmentId" = D."Id" AND NOT O."Deleted");
    GET DIAGNOSTICS row_count = ROW_COUNT;
    IF row_count > 0 THEN
        RAISE WARNING 'FinanceSubDepartments: % deleted budgets are restored with their full amounts, active orders use them',
            row_count;
    END IF;

    SELECT COUNT(*)
    INTO row_count
    FROM "PromasyCore"."VW_FinanceSources"
    WHERE NOT "Deleted"
      AND LEAST("UnassignedMaterials", "UnassignedEquipment", "UnassignedServices") < 0;
    IF row_count > 0 THEN
        RAISE WARNING '% finance sources have more funds assigned to sub-departments than their total amount', row_count;
    END IF;
END;
$$;

CREATE FUNCTION pg_temp.FN_BidStatusConverter(value text) RETURNS integer
AS
$$
BEGIN
    CASE value
        WHEN 'CREATED'
            THEN RETURN 1;
        WHEN 'SUBMITTED'
            THEN RETURN 2;
        WHEN 'POSTED_IN_PROZORRO'
            THEN RETURN 3;
        WHEN 'RECEIVED'
            THEN RETURN 4;
        WHEN 'NOT_RECEIVED'
            THEN RETURN 10;
        WHEN 'DECLINED'
            THEN RETURN 20;
        ELSE RAISE EXCEPTION 'Unknown bid status: %', COALESCE(value, 'NULL');
        END CASE;
END;
$$ LANGUAGE plpgsql;

INSERT INTO "PromasyCore"."OrderStatuses" ("Status", "OrderId", "CreatedDate", "ModifiedDate", "Deleted", "CreatorId",
    "ModifierId", OldId)
SELECT pg_temp.FN_BidStatusConverter(BS.status),
       O."Id",
       BS.created_date AT TIME ZONE 'Europe/Kiev',
       BS.modified_date AT TIME ZONE 'Europe/Kiev',
       BS.active IS NOT TRUE,
       pg_temp.FN_CreatorId(BS.created_by),
       pg_temp.FN_EmployeeId(BS.modified_by),
       BS.id
FROM promasy.bid_statuses BS
         JOIN "PromasyCore"."Orders" O ON O.OldId = BS.bid_id
ORDER BY BS.id;

-- CHECKS AFTER MIGRATION

DO
$$
DECLARE
    pair          text[];
    old_count     integer;
    new_count     integer;
    skipped_count integer;
    old_ids       text;
    mismatch      record;
BEGIN
    FOREACH pair SLICE 1 IN ARRAY ARRAY [
        ['cpv', 'Cpvs', 'FALSE'],
        ['addresses', 'Addresses', 'FALSE'],
        ['institutes', 'Organizations', 'FALSE'],
        ['departments', 'Departments', 'FALSE'],
        ['subdepartments', 'SubDepartments', 'FALSE'],
        ['employees', 'Employees', 'FALSE'],
        ['employees', 'EmployeeRoles', 'FALSE'],
        ['amount_units', 'Units', 'FALSE'],
        ['producers', 'Manufacturers', 'FALSE'],
        ['suppliers', 'Suppliers', 'FALSE'],
        ['reasons_for_suppl', 'ReasonForSupplierChoice', 'FALSE'],
        ['finances', 'FinanceSources', 'FALSE'],
        ['finance_dep', 'FinanceSubDepartments', 'T.finance_id IS NULL OR T.subdep_id IS NULL'],
        ['bids', 'Orders', 'T.finance_dep_id IS NULL OR T.finance_dep_id IN (SELECT id FROM promasy.finance_dep WHERE finance_id IS NULL OR subdep_id IS NULL)'],
        ['bid_statuses', 'OrderStatuses', 'T.bid_id IN (SELECT B.id FROM promasy.bids B LEFT JOIN promasy.finance_dep FD ON FD.id = B.finance_dep_id WHERE FD.finance_id IS NULL OR FD.subdep_id IS NULL)']]
        LOOP
            EXECUTE format('SELECT COUNT(*), COUNT(*) FILTER (WHERE %s) FROM promasy.%I T', pair[3], pair[1])
                INTO old_count, skipped_count;
            EXECUTE format('SELECT COUNT(*) FROM "PromasyCore".%I', pair[2]) INTO new_count;
            IF new_count <> old_count - skipped_count THEN
                RAISE EXCEPTION '"%": expected % records, migrated %', pair[2], old_count - skipped_count, new_count
                    USING HINT = 'Some records of the original database have empty or broken references';
            END IF;
            IF skipped_count > 0 THEN
                RAISE NOTICE '%: % records of % are skipped: their budget is empty (no source or sub-department) or missing',
                    pair[1], skipped_count, old_count;
            END IF;
        END LOOP;

    -- the new application counts such orders as 0, the original one subtracted them from the spent amount
    SELECT COUNT(*) INTO new_count FROM "PromasyCore"."Orders" WHERE NOT "Deleted" AND "OnePrice" * "Amount" < 0;
    IF new_count > 0 THEN
        RAISE WARNING '% active orders have a negative total: it is counted as 0, so less funds are left in their budgets',
            new_count;
    END IF;

    FOR mismatch IN
        SELECT T.Type, T.OldTotal, N.NewTotal
        FROM (SELECT pg_temp.FN_BidTypeConverter(type) AS Type, SUM(GREATEST(one_price * amount, 0)) AS OldTotal
              FROM promasy.bids
              WHERE active
              GROUP BY 1) T
                 FULL JOIN (SELECT "Type" AS Type, SUM("Total") AS NewTotal
                            FROM "PromasyCore"."Orders"
                            WHERE NOT "Deleted"
                            GROUP BY 1) N ON N.Type = T.Type
        WHERE T.OldTotal IS DISTINCT FROM N.NewTotal
        LOOP
            RAISE EXCEPTION 'Total of active orders with type % is %, expected %', mismatch.Type, mismatch.NewTotal,
                mismatch.OldTotal;
        END LOOP;

    -- the new application hides orders and rejects logins if any of the parents is deleted
    SELECT COUNT(*), string_agg(O.OldId::text, ', ' ORDER BY O.OldId)
    INTO new_count, old_ids
    FROM "PromasyCore"."Orders" O
             JOIN "PromasyCore"."FinanceSubDepartments" FD ON FD."Id" = O."FinanceSubDepartmentId"
             JOIN "PromasyCore"."FinanceSources" F ON F."Id" = FD."FinanceSourceId"
             JOIN "PromasyCore"."SubDepartments" SD ON SD."Id" = FD."SubDepartmentId"
             JOIN "PromasyCore"."Departments" D ON D."Id" = SD."DepartmentId"
             JOIN "PromasyCore"."Organizations" ORG ON ORG."Id" = D."OrganizationId"
    WHERE NOT O."Deleted"
      AND (F."Deleted" OR SD."Deleted" OR D."Deleted" OR ORG."Deleted");
    IF new_count > 0 THEN
        RAISE EXCEPTION '% active bids belong to a deleted finance source, sub-department, department or institute', new_count
            USING DETAIL = 'Ids in promasy.bids: ' || old_ids,
                HINT = 'Activate the parents or deactivate the bids in the schema "promasy" and run the script again';
    END IF;

    SELECT COUNT(*), string_agg(E.OldId::text, ', ' ORDER BY E.OldId)
    INTO new_count, old_ids
    FROM "PromasyCore"."Employees" E
             JOIN "PromasyCore"."SubDepartments" SD ON SD."Id" = E."SubDepartmentId"
             JOIN "PromasyCore"."Departments" D ON D."Id" = SD."DepartmentId"
             JOIN "PromasyCore"."Organizations" ORG ON ORG."Id" = D."OrganizationId"
    WHERE NOT E."Deleted"
      AND (SD."Deleted" OR D."Deleted" OR ORG."Deleted");
    IF new_count > 0 THEN
        RAISE EXCEPTION '% active employees belong to a deleted sub-department, department or institute', new_count
            USING DETAIL = 'Ids in promasy.employees: ' || old_ids,
                HINT = 'Activate the parents or deactivate the employees in the schema "promasy" and run the script again';
    END IF;

    SELECT COUNT(*)
    INTO new_count
    FROM "PromasyCore"."Orders"
    WHERE NOT "Deleted" AND "CatNum" IS NOT NULL AND "ManufacturerId" IS NULL;
    IF new_count > 0 THEN
        RAISE WARNING '% active orders have a catalogue number but no manufacturer: it must be selected to save such an order',
            new_count;
    END IF;

    SELECT COUNT(*)
    INTO new_count
    FROM (SELECT 1
          FROM "PromasyCore"."FinanceSubDepartments"
          WHERE NOT "Deleted"
          GROUP BY "FinanceSourceId", "SubDepartmentId"
          HAVING COUNT(*) > 1) SQ;
    IF new_count > 0 THEN
        RAISE EXCEPTION '% sub-departments have several active budgets of the same finance source', new_count;
    END IF;

    SELECT COUNT(*) - COUNT(DISTINCT "UserName") INTO new_count FROM "PromasyCore"."Employees";
    IF new_count > 0 THEN
        RAISE EXCEPTION 'User names are not unique';
    END IF;
END;
$$;

-- MIGRATION END

-- CLEANUP
ALTER TABLE "PromasyCore"."Addresses"
    DROP COLUMN OldId;

ALTER TABLE "PromasyCore"."Units"
    DROP COLUMN OldId;

ALTER TABLE "PromasyCore"."Orders"
    DROP COLUMN OldId;

ALTER TABLE "PromasyCore"."OrderStatuses"
    DROP COLUMN OldId;

ALTER TABLE "PromasyCore"."Departments"
    DROP COLUMN OldId;

ALTER TABLE "PromasyCore"."Employees"
    DROP COLUMN OldId;

ALTER TABLE "PromasyCore"."FinanceSubDepartments"
    DROP COLUMN OldId;

ALTER TABLE "PromasyCore"."FinanceSources"
    DROP COLUMN OldId;

ALTER TABLE "PromasyCore"."Organizations"
    DROP COLUMN OldId;

ALTER TABLE "PromasyCore"."Manufacturers"
    DROP COLUMN OldId;

ALTER TABLE "PromasyCore"."ReasonForSupplierChoice"
    DROP COLUMN OldId;

ALTER TABLE "PromasyCore"."SubDepartments"
    DROP COLUMN OldId;

ALTER TABLE "PromasyCore"."Suppliers"
    DROP COLUMN OldId;

-- functions in pg_temp are dropped at the end of the session

COMMIT;
