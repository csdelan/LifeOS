-- 0077__date_parsers_bad_zone.sql
-- `bsk.try_to_date` and `bsk.try_to_timestamptz` answer NULL for a value they can't read, so one
-- bad attribute can't fail a view. They caught a malformed value and a field out of range, but a
-- time zone Postgres doesn't know raises invalid_parameter_value (22023) and an offset out of range
-- raises invalid_time_zone_displacement_value (22009). `bsk set` stores `due` and `start` as typed,
-- so one such value failed `v_subject` on every read (code review CR171).
--
-- Every value that parsed before parses the same. No index calls either function.

CREATE OR REPLACE FUNCTION bsk.try_to_date(value text)
 RETURNS date
 LANGUAGE plpgsql
 STABLE PARALLEL SAFE STRICT
AS $function$
BEGIN
    RETURN value::date;
EXCEPTION
    WHEN invalid_datetime_format OR datetime_field_overflow
        OR invalid_parameter_value OR invalid_time_zone_displacement_value THEN
        RETURN NULL;
END;
$function$;

CREATE OR REPLACE FUNCTION bsk.try_to_timestamptz(value text)
 RETURNS timestamp with time zone
 LANGUAGE plpgsql
 STABLE PARALLEL SAFE STRICT
AS $function$
BEGIN
    RETURN value::timestamptz;
EXCEPTION
    WHEN invalid_datetime_format OR datetime_field_overflow
        OR invalid_parameter_value OR invalid_time_zone_displacement_value THEN
        RETURN NULL;
END;
$function$;
