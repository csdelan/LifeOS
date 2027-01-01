-- 0080__parking.sql
-- INBOX-5: parking an item until a day. A triage marker can now say `parked`, with the day it comes
-- back in `until` (yyyy-MM-dd, a home-zone day). Until that day the item is out of the Inbox; from
-- that day on it is in it again, with no job to run and nothing written: the views read the day.
-- Newest marker wins as before, so flagging brings it back sooner, and dismissing or promoting it
-- ends the parking. An archived or finished item doesn't come back.

-- NOT VALID, as 0062's checks: no marker written before this says parked.
ALTER TABLE bsk.event ADD CONSTRAINT event_triage_parked_until_check
    CHECK (kind <> 'triage' OR (payload->>'state') IS DISTINCT FROM 'parked'
           OR coalesce(bsk.is_iso_date_text(payload->>'until'), false))
    NOT VALID;

-- What's parked past a day is looked up by that day, so Focus and the Parked list read only the
-- markers still ahead, however many captures there have been.
CREATE INDEX event_triage_parked_idx ON bsk.event ((payload->>'until'))
    WHERE kind = 'triage' AND payload->>'state' = 'parked';

CREATE OR REPLACE VIEW bsk.v_inbox AS
WITH latest_triage AS (
    SELECT DISTINCT ON (e.payload->>'item_id')
        e.payload->>'item_id'   AS item_id,
        e.payload->>'item_kind' AS item_kind,
        e.payload->>'state'     AS state,
        e.id                    AS triage_event_id,
        e.occurred_at           AS triaged_at,
        bsk.try_to_date(e.payload->>'until') AS until
    FROM bsk.event e
    WHERE e.kind = 'triage'
    ORDER BY e.payload->>'item_id', e.occurred_at DESC, e.recorded_at DESC, e.id DESC
)
SELECT
    lt.item_id::uuid   AS item_id,
    lt.item_kind       AS item_kind,
    lt.triage_event_id AS triage_event_id,
    lt.triaged_at      AS triaged_at,
    s.urn              AS subject_urn,
    s.type             AS subject_type,
    s.title            AS subject_title,
    ev.kind            AS event_kind,
    a.content          AS event_content,
    CASE WHEN lt.state = 'parked' THEN lt.until END AS came_back_on
FROM latest_triage lt
LEFT JOIN bsk.subject s ON lt.item_kind = 'subject' AND s.id = lt.item_id::uuid
LEFT JOIN bsk.event ev ON lt.item_kind = 'event' AND ev.id = lt.item_id::uuid
LEFT JOIN bsk.artifact a ON a.id = ev.artifact_id
LEFT JOIN bsk_derived.subject_current_source sc ON lt.item_kind = 'subject' AND sc.subject_id = lt.item_id::uuid
WHERE (lt.state = 'flagged' OR (lt.state = 'parked' AND lt.until <= (SELECT bsk.home_today())))
  AND (s.id IS NULL OR NOT bsk.is_archived(s.id))
  AND NOT bsk.is_terminal_status(sc.status);

COMMENT ON VIEW bsk.v_inbox IS
    'INBOX-1, INBOX-5: items whose newest triage marker is `flagged`, or `parked` until a day that has come (came_back_on says which day), minus archived (D9) and terminal-status (D7) subjects. Attention only; resolution lives in the Status field. See docs/pilot/inbox-attention-vs-status.md.';

CREATE OR REPLACE VIEW bsk.v_inbox_resolved AS
WITH latest_triage AS (
    SELECT DISTINCT ON (e.payload->>'item_id')
        e.payload->>'item_id'   AS item_id,
        e.payload->>'item_kind' AS item_kind,
        e.payload->>'state'     AS state,
        e.id                    AS triage_event_id,
        e.occurred_at           AS triaged_at
    FROM bsk.event e
    WHERE e.kind = 'triage'
    ORDER BY e.payload->>'item_id', e.occurred_at DESC, e.recorded_at DESC, e.id DESC
)
SELECT
    lt.item_id::uuid   AS item_id,
    lt.item_kind       AS item_kind,
    lt.triage_event_id AS triage_event_id,
    lt.triaged_at      AS triaged_at,
    CASE WHEN lt.state IN ('flagged', 'parked') THEN 'status' ELSE lt.state END AS resolution,
    CASE WHEN lt.state IN ('flagged', 'parked') THEN greatest(lt.triaged_at, sc.status_occurred_at)
         ELSE lt.triaged_at END AS resolved_at,
    sc.status          AS subject_status,
    bsk.is_terminal_status(sc.status) AS subject_status_terminal,
    s.urn              AS subject_urn,
    s.type             AS subject_type,
    s.title            AS subject_title,
    ev.kind            AS event_kind,
    a.content          AS event_content
FROM latest_triage lt
LEFT JOIN bsk.subject s ON lt.item_kind = 'subject' AND s.id = lt.item_id::uuid
LEFT JOIN bsk.event ev ON lt.item_kind = 'event' AND ev.id = lt.item_id::uuid
LEFT JOIN bsk.artifact a ON a.id = ev.artifact_id
LEFT JOIN bsk_derived.subject_current_source sc ON lt.item_kind = 'subject' AND sc.subject_id = lt.item_id::uuid
WHERE (s.id IS NULL OR NOT bsk.is_archived(s.id))
  AND (lt.state NOT IN ('flagged', 'parked') OR bsk.is_terminal_status(sc.status));

COMMENT ON VIEW bsk.v_inbox_resolved IS
    'Items that were triaged and have left the inbox (dismissed, promoted, or a terminal Status), minus archived subjects (D9) and what is parked (INBOX-5, v_parked). Drives the web Inbox''s Resolved view and Back to Inbox.';

CREATE VIEW bsk.v_parked AS
WITH marker AS (
    SELECT e.payload->>'item_id'   AS item_id,
           e.payload->>'item_kind' AS item_kind,
           e.id                    AS triage_event_id,
           e.occurred_at           AS triaged_at,
           bsk.try_to_date(e.payload->>'until') AS parked_until
    FROM bsk.event e
    WHERE e.kind = 'triage'
      AND e.payload->>'state' = 'parked'
      AND e.payload->>'until' > (SELECT to_char(bsk.home_today(), 'YYYY-MM-DD'))
      AND NOT EXISTS (
          SELECT 1 FROM bsk.event n
          WHERE n.kind = 'triage'
            AND n.payload->>'item_id' = e.payload->>'item_id'
            AND (n.occurred_at, n.recorded_at, n.id) > (e.occurred_at, e.recorded_at, e.id))
)
SELECT
    m.item_id::uuid   AS item_id,
    m.item_kind       AS item_kind,
    m.triage_event_id AS triage_event_id,
    m.triaged_at      AS triaged_at,
    s.urn             AS subject_urn,
    s.type            AS subject_type,
    s.title           AS subject_title,
    ev.kind           AS event_kind,
    a.content         AS event_content,
    m.parked_until    AS parked_until
FROM marker m
LEFT JOIN bsk.subject s ON m.item_kind = 'subject' AND s.id = m.item_id::uuid
LEFT JOIN bsk.event ev ON m.item_kind = 'event' AND ev.id = m.item_id::uuid
LEFT JOIN bsk.artifact a ON a.id = ev.artifact_id
LEFT JOIN bsk_derived.subject_current_source sc ON m.item_kind = 'subject' AND sc.subject_id = m.item_id::uuid
WHERE (s.id IS NULL OR NOT bsk.is_archived(s.id))
  AND NOT bsk.is_terminal_status(sc.status);

COMMENT ON VIEW bsk.v_parked IS
    'INBOX-5: items parked until a day still ahead (parked_until), which is when v_inbox shows them again; minus archived and terminal-status subjects. Focus leaves these Tasks out.';

GRANT SELECT ON bsk.v_parked TO bsk_reader;
