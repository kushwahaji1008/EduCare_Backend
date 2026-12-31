-- Rollback V018: Drops newly added Admissions CRM tables and columns.
START TRANSACTION;

DROP TABLE IF EXISTS public.admission_enrollment_records;
DROP TABLE IF EXISTS public.admission_communications;
DROP TABLE IF EXISTS public.admission_status_history;
DROP TABLE IF EXISTS public.lead_assignment_history;
DROP TABLE IF EXISTS public.admission_crm_settings;

ALTER TABLE public.admission_reviews
    DROP COLUMN IF EXISTS reason,
    DROP COLUMN IF EXISTS action;

ALTER TABLE public.admission_documents
    DROP COLUMN IF EXISTS verified_at_utc,
    DROP COLUMN IF EXISTS verified_by_user_id,
    DROP COLUMN IF EXISTS replaced_by_document_id,
    DROP COLUMN IF EXISTS reupload_requested,
    DROP COLUMN IF EXISTS rejection_reason;

ALTER TABLE public.admissions
    DROP COLUMN IF EXISTS updated_by_user_id,
    DROP COLUMN IF EXISTS created_by_user_id,
    DROP COLUMN IF EXISTS submitted_at_utc,
    DROP COLUMN IF EXISTS reviewed_at_utc,
    DROP COLUMN IF EXISTS reviewed_by_user_id,
    DROP COLUMN IF EXISTS assigned_reviewer_user_id,
    DROP COLUMN IF EXISTS target_class_or_batch_id,
    DROP COLUMN IF EXISTS target_session_id;

ALTER TABLE public.admission_checklist_templates
    DROP COLUMN IF EXISTS program_code;

ALTER TABLE public.demo_sessions
    DROP COLUMN IF EXISTS updated_at_utc,
    DROP COLUMN IF EXISTS created_by_user_id,
    DROP COLUMN IF EXISTS ends_at_utc,
    DROP COLUMN IF EXISTS room_id,
    DROP COLUMN IF EXISTS teacher_employee_id,
    DROP COLUMN IF EXISTS batch_id;

ALTER TABLE public.follow_ups
    DROP COLUMN IF EXISTS rescheduled_from_id,
    DROP COLUMN IF EXISTS completed_at_utc,
    DROP COLUMN IF EXISTS status,
    DROP COLUMN IF EXISTS branch_id;

ALTER TABLE public.leads
    DROP COLUMN IF EXISTS updated_by_user_id,
    DROP COLUMN IF EXISTS created_by_user_id,
    DROP COLUMN IF EXISTS last_contacted_at_utc,
    DROP COLUMN IF EXISTS score_breakdown_json,
    DROP COLUMN IF EXISTS lead_score_band,
    DROP COLUMN IF EXISTS lead_score,
    DROP COLUMN IF EXISTS preferred_contact_method,
    DROP COLUMN IF EXISTS campaign_reference,
    DROP COLUMN IF EXISTS campaign_name,
    DROP COLUMN IF EXISTS normalized_phone;

COMMIT;
