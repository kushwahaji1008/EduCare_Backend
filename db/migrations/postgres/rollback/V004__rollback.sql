-- Rollback V004: Reverts LearningDbContext + ExamDbContext + AttendanceDbContext


-- === Source: learning_down.sql ===
START TRANSACTION;
DROP POLICY IF EXISTS lms_courses_tenant_isolation ON public.lms_courses;
DROP POLICY IF EXISTS lms_courses_tenant_isolation_permissive ON public.lms_courses;
DROP POLICY IF EXISTS lms_courses_tenant_or_platform_scope ON public.lms_courses;
DROP POLICY IF EXISTS lms_courses_self_or_platform ON public.lms_courses;
DROP POLICY IF EXISTS lms_courses_tenant_or_self ON public.lms_courses;
DROP POLICY IF EXISTS lms_courses_read_scope ON public.lms_courses;
DROP POLICY IF EXISTS lms_courses_write_scope ON public.lms_courses;
ALTER TABLE public.lms_courses NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.lms_courses DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS lms_modules_tenant_isolation ON public.lms_modules;
DROP POLICY IF EXISTS lms_modules_tenant_isolation_permissive ON public.lms_modules;
DROP POLICY IF EXISTS lms_modules_tenant_or_platform_scope ON public.lms_modules;
DROP POLICY IF EXISTS lms_modules_self_or_platform ON public.lms_modules;
DROP POLICY IF EXISTS lms_modules_tenant_or_self ON public.lms_modules;
DROP POLICY IF EXISTS lms_modules_read_scope ON public.lms_modules;
DROP POLICY IF EXISTS lms_modules_write_scope ON public.lms_modules;
ALTER TABLE public.lms_modules NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.lms_modules DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS lms_lessons_tenant_isolation ON public.lms_lessons;
DROP POLICY IF EXISTS lms_lessons_tenant_isolation_permissive ON public.lms_lessons;
DROP POLICY IF EXISTS lms_lessons_tenant_or_platform_scope ON public.lms_lessons;
DROP POLICY IF EXISTS lms_lessons_self_or_platform ON public.lms_lessons;
DROP POLICY IF EXISTS lms_lessons_tenant_or_self ON public.lms_lessons;
DROP POLICY IF EXISTS lms_lessons_read_scope ON public.lms_lessons;
DROP POLICY IF EXISTS lms_lessons_write_scope ON public.lms_lessons;
ALTER TABLE public.lms_lessons NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.lms_lessons DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS lesson_completions_tenant_isolation ON public.lesson_completions;
DROP POLICY IF EXISTS lesson_completions_tenant_isolation_permissive ON public.lesson_completions;
DROP POLICY IF EXISTS lesson_completions_tenant_or_platform_scope ON public.lesson_completions;
DROP POLICY IF EXISTS lesson_completions_self_or_platform ON public.lesson_completions;
DROP POLICY IF EXISTS lesson_completions_tenant_or_self ON public.lesson_completions;
DROP POLICY IF EXISTS lesson_completions_read_scope ON public.lesson_completions;
DROP POLICY IF EXISTS lesson_completions_write_scope ON public.lesson_completions;
ALTER TABLE public.lesson_completions NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.lesson_completions DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS assignments_tenant_isolation ON public.assignments;
DROP POLICY IF EXISTS assignments_tenant_isolation_permissive ON public.assignments;
DROP POLICY IF EXISTS assignments_tenant_or_platform_scope ON public.assignments;
DROP POLICY IF EXISTS assignments_self_or_platform ON public.assignments;
DROP POLICY IF EXISTS assignments_tenant_or_self ON public.assignments;
DROP POLICY IF EXISTS assignments_read_scope ON public.assignments;
DROP POLICY IF EXISTS assignments_write_scope ON public.assignments;
ALTER TABLE public.assignments NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.assignments DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS assignment_submissions_tenant_isolation ON public.assignment_submissions;
DROP POLICY IF EXISTS assignment_submissions_tenant_isolation_permissive ON public.assignment_submissions;
DROP POLICY IF EXISTS assignment_submissions_tenant_or_platform_scope ON public.assignment_submissions;
DROP POLICY IF EXISTS assignment_submissions_self_or_platform ON public.assignment_submissions;
DROP POLICY IF EXISTS assignment_submissions_tenant_or_self ON public.assignment_submissions;
DROP POLICY IF EXISTS assignment_submissions_read_scope ON public.assignment_submissions;
DROP POLICY IF EXISTS assignment_submissions_write_scope ON public.assignment_submissions;
ALTER TABLE public.assignment_submissions NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.assignment_submissions DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS doubt_tickets_tenant_isolation ON public.doubt_tickets;
DROP POLICY IF EXISTS doubt_tickets_tenant_isolation_permissive ON public.doubt_tickets;
DROP POLICY IF EXISTS doubt_tickets_tenant_or_platform_scope ON public.doubt_tickets;
DROP POLICY IF EXISTS doubt_tickets_self_or_platform ON public.doubt_tickets;
DROP POLICY IF EXISTS doubt_tickets_tenant_or_self ON public.doubt_tickets;
DROP POLICY IF EXISTS doubt_tickets_read_scope ON public.doubt_tickets;
DROP POLICY IF EXISTS doubt_tickets_write_scope ON public.doubt_tickets;
ALTER TABLE public.doubt_tickets NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.doubt_tickets DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS coaching_batch_profiles_tenant_isolation ON public.coaching_batch_profiles;
DROP POLICY IF EXISTS coaching_batch_profiles_tenant_isolation_permissive ON public.coaching_batch_profiles;
DROP POLICY IF EXISTS coaching_batch_profiles_tenant_or_platform_scope ON public.coaching_batch_profiles;
DROP POLICY IF EXISTS coaching_batch_profiles_self_or_platform ON public.coaching_batch_profiles;
DROP POLICY IF EXISTS coaching_batch_profiles_tenant_or_self ON public.coaching_batch_profiles;
DROP POLICY IF EXISTS coaching_batch_profiles_read_scope ON public.coaching_batch_profiles;
DROP POLICY IF EXISTS coaching_batch_profiles_write_scope ON public.coaching_batch_profiles;
ALTER TABLE public.coaching_batch_profiles NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.coaching_batch_profiles DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS trial_class_bookings_tenant_isolation ON public.trial_class_bookings;
DROP POLICY IF EXISTS trial_class_bookings_tenant_isolation_permissive ON public.trial_class_bookings;
DROP POLICY IF EXISTS trial_class_bookings_tenant_or_platform_scope ON public.trial_class_bookings;
DROP POLICY IF EXISTS trial_class_bookings_self_or_platform ON public.trial_class_bookings;
DROP POLICY IF EXISTS trial_class_bookings_tenant_or_self ON public.trial_class_bookings;
DROP POLICY IF EXISTS trial_class_bookings_read_scope ON public.trial_class_bookings;
DROP POLICY IF EXISTS trial_class_bookings_write_scope ON public.trial_class_bookings;
ALTER TABLE public.trial_class_bookings NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.trial_class_bookings DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS batch_transfer_records_tenant_isolation ON public.batch_transfer_records;
DROP POLICY IF EXISTS batch_transfer_records_tenant_isolation_permissive ON public.batch_transfer_records;
DROP POLICY IF EXISTS batch_transfer_records_tenant_or_platform_scope ON public.batch_transfer_records;
DROP POLICY IF EXISTS batch_transfer_records_self_or_platform ON public.batch_transfer_records;
DROP POLICY IF EXISTS batch_transfer_records_tenant_or_self ON public.batch_transfer_records;
DROP POLICY IF EXISTS batch_transfer_records_read_scope ON public.batch_transfer_records;
DROP POLICY IF EXISTS batch_transfer_records_write_scope ON public.batch_transfer_records;
ALTER TABLE public.batch_transfer_records NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.batch_transfer_records DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS school_houses_tenant_isolation ON public.school_houses;
DROP POLICY IF EXISTS school_houses_tenant_isolation_permissive ON public.school_houses;
DROP POLICY IF EXISTS school_houses_tenant_or_platform_scope ON public.school_houses;
DROP POLICY IF EXISTS school_houses_self_or_platform ON public.school_houses;
DROP POLICY IF EXISTS school_houses_tenant_or_self ON public.school_houses;
DROP POLICY IF EXISTS school_houses_read_scope ON public.school_houses;
DROP POLICY IF EXISTS school_houses_write_scope ON public.school_houses;
ALTER TABLE public.school_houses NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.school_houses DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS school_activities_tenant_isolation ON public.school_activities;
DROP POLICY IF EXISTS school_activities_tenant_isolation_permissive ON public.school_activities;
DROP POLICY IF EXISTS school_activities_tenant_or_platform_scope ON public.school_activities;
DROP POLICY IF EXISTS school_activities_self_or_platform ON public.school_activities;
DROP POLICY IF EXISTS school_activities_tenant_or_self ON public.school_activities;
DROP POLICY IF EXISTS school_activities_read_scope ON public.school_activities;
DROP POLICY IF EXISTS school_activities_write_scope ON public.school_activities;
ALTER TABLE public.school_activities NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.school_activities DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS school_diary_entries_tenant_isolation ON public.school_diary_entries;
DROP POLICY IF EXISTS school_diary_entries_tenant_isolation_permissive ON public.school_diary_entries;
DROP POLICY IF EXISTS school_diary_entries_tenant_or_platform_scope ON public.school_diary_entries;
DROP POLICY IF EXISTS school_diary_entries_self_or_platform ON public.school_diary_entries;
DROP POLICY IF EXISTS school_diary_entries_tenant_or_self ON public.school_diary_entries;
DROP POLICY IF EXISTS school_diary_entries_read_scope ON public.school_diary_entries;
DROP POLICY IF EXISTS school_diary_entries_write_scope ON public.school_diary_entries;
ALTER TABLE public.school_diary_entries NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.school_diary_entries DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS ptm_bookings_tenant_isolation ON public.ptm_bookings;
DROP POLICY IF EXISTS ptm_bookings_tenant_isolation_permissive ON public.ptm_bookings;
DROP POLICY IF EXISTS ptm_bookings_tenant_or_platform_scope ON public.ptm_bookings;
DROP POLICY IF EXISTS ptm_bookings_self_or_platform ON public.ptm_bookings;
DROP POLICY IF EXISTS ptm_bookings_tenant_or_self ON public.ptm_bookings;
DROP POLICY IF EXISTS ptm_bookings_read_scope ON public.ptm_bookings;
DROP POLICY IF EXISTS ptm_bookings_write_scope ON public.ptm_bookings;
ALTER TABLE public.ptm_bookings NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.ptm_bookings DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS student_certificates_tenant_isolation ON public.student_certificates;
DROP POLICY IF EXISTS student_certificates_tenant_isolation_permissive ON public.student_certificates;
DROP POLICY IF EXISTS student_certificates_tenant_or_platform_scope ON public.student_certificates;
DROP POLICY IF EXISTS student_certificates_self_or_platform ON public.student_certificates;
DROP POLICY IF EXISTS student_certificates_tenant_or_self ON public.student_certificates;
DROP POLICY IF EXISTS student_certificates_read_scope ON public.student_certificates;
DROP POLICY IF EXISTS student_certificates_write_scope ON public.student_certificates;
ALTER TABLE public.student_certificates NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.student_certificates DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS student_promotion_records_tenant_isolation ON public.student_promotion_records;
DROP POLICY IF EXISTS student_promotion_records_tenant_isolation_permissive ON public.student_promotion_records;
DROP POLICY IF EXISTS student_promotion_records_tenant_or_platform_scope ON public.student_promotion_records;
DROP POLICY IF EXISTS student_promotion_records_self_or_platform ON public.student_promotion_records;
DROP POLICY IF EXISTS student_promotion_records_tenant_or_self ON public.student_promotion_records;
DROP POLICY IF EXISTS student_promotion_records_read_scope ON public.student_promotion_records;
DROP POLICY IF EXISTS student_promotion_records_write_scope ON public.student_promotion_records;
ALTER TABLE public.student_promotion_records NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.student_promotion_records DISABLE ROW LEVEL SECURITY;

DROP TABLE assignment_submissions;

DROP TABLE batch_transfer_records;

DROP TABLE doubt_tickets;

DROP TABLE lesson_completions;

DROP TABLE ptm_bookings;

DROP TABLE school_activities;

DROP TABLE school_diary_entries;

DROP TABLE school_houses;

DROP TABLE student_certificates;

DROP TABLE student_promotion_records;

DROP TABLE trial_class_bookings;

DROP TABLE assignments;

DROP TABLE lms_lessons;

DROP TABLE coaching_batch_profiles;

DROP TABLE lms_modules;

DROP TABLE lms_courses;

DELETE FROM public.__ef_migrations_learning
WHERE migration_id = '20261227225006_InitialLearning';

COMMIT;



-- === Source: exam_down.sql ===
START TRANSACTION;
DROP POLICY IF EXISTS grading_scales_tenant_isolation ON public.grading_scales;
DROP POLICY IF EXISTS grading_scales_tenant_isolation_permissive ON public.grading_scales;
DROP POLICY IF EXISTS grading_scales_tenant_or_platform_scope ON public.grading_scales;
DROP POLICY IF EXISTS grading_scales_self_or_platform ON public.grading_scales;
DROP POLICY IF EXISTS grading_scales_tenant_or_self ON public.grading_scales;
DROP POLICY IF EXISTS grading_scales_read_scope ON public.grading_scales;
DROP POLICY IF EXISTS grading_scales_write_scope ON public.grading_scales;
ALTER TABLE public.grading_scales NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.grading_scales DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS grade_bands_tenant_isolation ON public.grade_bands;
DROP POLICY IF EXISTS grade_bands_tenant_isolation_permissive ON public.grade_bands;
DROP POLICY IF EXISTS grade_bands_tenant_or_platform_scope ON public.grade_bands;
DROP POLICY IF EXISTS grade_bands_self_or_platform ON public.grade_bands;
DROP POLICY IF EXISTS grade_bands_tenant_or_self ON public.grade_bands;
DROP POLICY IF EXISTS grade_bands_read_scope ON public.grade_bands;
DROP POLICY IF EXISTS grade_bands_write_scope ON public.grade_bands;
ALTER TABLE public.grade_bands NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.grade_bands DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS test_series_tenant_isolation ON public.test_series;
DROP POLICY IF EXISTS test_series_tenant_isolation_permissive ON public.test_series;
DROP POLICY IF EXISTS test_series_tenant_or_platform_scope ON public.test_series;
DROP POLICY IF EXISTS test_series_self_or_platform ON public.test_series;
DROP POLICY IF EXISTS test_series_tenant_or_self ON public.test_series;
DROP POLICY IF EXISTS test_series_read_scope ON public.test_series;
DROP POLICY IF EXISTS test_series_write_scope ON public.test_series;
ALTER TABLE public.test_series NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.test_series DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS exams_tenant_isolation ON public.exams;
DROP POLICY IF EXISTS exams_tenant_isolation_permissive ON public.exams;
DROP POLICY IF EXISTS exams_tenant_or_platform_scope ON public.exams;
DROP POLICY IF EXISTS exams_self_or_platform ON public.exams;
DROP POLICY IF EXISTS exams_tenant_or_self ON public.exams;
DROP POLICY IF EXISTS exams_read_scope ON public.exams;
DROP POLICY IF EXISTS exams_write_scope ON public.exams;
ALTER TABLE public.exams NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.exams DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS exam_subjects_tenant_isolation ON public.exam_subjects;
DROP POLICY IF EXISTS exam_subjects_tenant_isolation_permissive ON public.exam_subjects;
DROP POLICY IF EXISTS exam_subjects_tenant_or_platform_scope ON public.exam_subjects;
DROP POLICY IF EXISTS exam_subjects_self_or_platform ON public.exam_subjects;
DROP POLICY IF EXISTS exam_subjects_tenant_or_self ON public.exam_subjects;
DROP POLICY IF EXISTS exam_subjects_read_scope ON public.exam_subjects;
DROP POLICY IF EXISTS exam_subjects_write_scope ON public.exam_subjects;
ALTER TABLE public.exam_subjects NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.exam_subjects DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS exam_roster_entries_tenant_isolation ON public.exam_roster_entries;
DROP POLICY IF EXISTS exam_roster_entries_tenant_isolation_permissive ON public.exam_roster_entries;
DROP POLICY IF EXISTS exam_roster_entries_tenant_or_platform_scope ON public.exam_roster_entries;
DROP POLICY IF EXISTS exam_roster_entries_self_or_platform ON public.exam_roster_entries;
DROP POLICY IF EXISTS exam_roster_entries_tenant_or_self ON public.exam_roster_entries;
DROP POLICY IF EXISTS exam_roster_entries_read_scope ON public.exam_roster_entries;
DROP POLICY IF EXISTS exam_roster_entries_write_scope ON public.exam_roster_entries;
ALTER TABLE public.exam_roster_entries NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.exam_roster_entries DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS exam_marks_tenant_isolation ON public.exam_marks;
DROP POLICY IF EXISTS exam_marks_tenant_isolation_permissive ON public.exam_marks;
DROP POLICY IF EXISTS exam_marks_tenant_or_platform_scope ON public.exam_marks;
DROP POLICY IF EXISTS exam_marks_self_or_platform ON public.exam_marks;
DROP POLICY IF EXISTS exam_marks_tenant_or_self ON public.exam_marks;
DROP POLICY IF EXISTS exam_marks_read_scope ON public.exam_marks;
DROP POLICY IF EXISTS exam_marks_write_scope ON public.exam_marks;
ALTER TABLE public.exam_marks NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.exam_marks DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS result_reevaluation_requests_tenant_isolation ON public.result_reevaluation_requests;
DROP POLICY IF EXISTS result_reevaluation_requests_tenant_isolation_permissive ON public.result_reevaluation_requests;
DROP POLICY IF EXISTS result_reevaluation_requests_tenant_or_platform_scope ON public.result_reevaluation_requests;
DROP POLICY IF EXISTS result_reevaluation_requests_self_or_platform ON public.result_reevaluation_requests;
DROP POLICY IF EXISTS result_reevaluation_requests_tenant_or_self ON public.result_reevaluation_requests;
DROP POLICY IF EXISTS result_reevaluation_requests_read_scope ON public.result_reevaluation_requests;
DROP POLICY IF EXISTS result_reevaluation_requests_write_scope ON public.result_reevaluation_requests;
ALTER TABLE public.result_reevaluation_requests NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.result_reevaluation_requests DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS question_bank_items_tenant_isolation ON public.question_bank_items;
DROP POLICY IF EXISTS question_bank_items_tenant_isolation_permissive ON public.question_bank_items;
DROP POLICY IF EXISTS question_bank_items_tenant_or_platform_scope ON public.question_bank_items;
DROP POLICY IF EXISTS question_bank_items_self_or_platform ON public.question_bank_items;
DROP POLICY IF EXISTS question_bank_items_tenant_or_self ON public.question_bank_items;
DROP POLICY IF EXISTS question_bank_items_read_scope ON public.question_bank_items;
DROP POLICY IF EXISTS question_bank_items_write_scope ON public.question_bank_items;
ALTER TABLE public.question_bank_items NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.question_bank_items DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS test_blueprints_tenant_isolation ON public.test_blueprints;
DROP POLICY IF EXISTS test_blueprints_tenant_isolation_permissive ON public.test_blueprints;
DROP POLICY IF EXISTS test_blueprints_tenant_or_platform_scope ON public.test_blueprints;
DROP POLICY IF EXISTS test_blueprints_self_or_platform ON public.test_blueprints;
DROP POLICY IF EXISTS test_blueprints_tenant_or_self ON public.test_blueprints;
DROP POLICY IF EXISTS test_blueprints_read_scope ON public.test_blueprints;
DROP POLICY IF EXISTS test_blueprints_write_scope ON public.test_blueprints;
ALTER TABLE public.test_blueprints NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.test_blueprints DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS online_test_attempts_tenant_isolation ON public.online_test_attempts;
DROP POLICY IF EXISTS online_test_attempts_tenant_isolation_permissive ON public.online_test_attempts;
DROP POLICY IF EXISTS online_test_attempts_tenant_or_platform_scope ON public.online_test_attempts;
DROP POLICY IF EXISTS online_test_attempts_self_or_platform ON public.online_test_attempts;
DROP POLICY IF EXISTS online_test_attempts_tenant_or_self ON public.online_test_attempts;
DROP POLICY IF EXISTS online_test_attempts_read_scope ON public.online_test_attempts;
DROP POLICY IF EXISTS online_test_attempts_write_scope ON public.online_test_attempts;
ALTER TABLE public.online_test_attempts NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.online_test_attempts DISABLE ROW LEVEL SECURITY;

DROP TABLE exam_roster_entries;

DROP TABLE grade_bands;

DROP TABLE online_test_attempts;

DROP TABLE question_bank_items;

DROP TABLE result_reevaluation_requests;

DROP TABLE test_blueprints;

DROP TABLE test_series;

DROP TABLE grading_scales;

DROP TABLE exam_marks;

DROP TABLE exam_subjects;

DROP TABLE exams;

DELETE FROM public.__ef_migrations_exam
WHERE migration_id = '20261227225000_InitialExam';

COMMIT;



-- === Source: attendance_down.sql ===
START TRANSACTION;
DROP POLICY IF EXISTS attendance_sync_logs_tenant_isolation ON public.attendance_sync_logs;
DROP POLICY IF EXISTS attendance_sync_logs_tenant_isolation_permissive ON public.attendance_sync_logs;
DROP POLICY IF EXISTS attendance_sync_logs_tenant_or_platform_scope ON public.attendance_sync_logs;
DROP POLICY IF EXISTS attendance_sync_logs_self_or_platform ON public.attendance_sync_logs;
DROP POLICY IF EXISTS attendance_sync_logs_tenant_or_self ON public.attendance_sync_logs;
DROP POLICY IF EXISTS attendance_sync_logs_read_scope ON public.attendance_sync_logs;
DROP POLICY IF EXISTS attendance_sync_logs_write_scope ON public.attendance_sync_logs;
ALTER TABLE public.attendance_sync_logs NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.attendance_sync_logs DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS attendance_devices_tenant_isolation ON public.attendance_devices;
DROP POLICY IF EXISTS attendance_devices_tenant_isolation_permissive ON public.attendance_devices;
DROP POLICY IF EXISTS attendance_devices_tenant_or_platform_scope ON public.attendance_devices;
DROP POLICY IF EXISTS attendance_devices_self_or_platform ON public.attendance_devices;
DROP POLICY IF EXISTS attendance_devices_tenant_or_self ON public.attendance_devices;
DROP POLICY IF EXISTS attendance_devices_read_scope ON public.attendance_devices;
DROP POLICY IF EXISTS attendance_devices_write_scope ON public.attendance_devices;
ALTER TABLE public.attendance_devices NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.attendance_devices DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS employee_attendance_tenant_isolation ON public.employee_attendance;
DROP POLICY IF EXISTS employee_attendance_tenant_isolation_permissive ON public.employee_attendance;
DROP POLICY IF EXISTS employee_attendance_tenant_or_platform_scope ON public.employee_attendance;
DROP POLICY IF EXISTS employee_attendance_self_or_platform ON public.employee_attendance;
DROP POLICY IF EXISTS employee_attendance_tenant_or_self ON public.employee_attendance;
DROP POLICY IF EXISTS employee_attendance_read_scope ON public.employee_attendance;
DROP POLICY IF EXISTS employee_attendance_write_scope ON public.employee_attendance;
ALTER TABLE public.employee_attendance NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.employee_attendance DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS attendance_corrections_tenant_isolation ON public.attendance_corrections;
DROP POLICY IF EXISTS attendance_corrections_tenant_isolation_permissive ON public.attendance_corrections;
DROP POLICY IF EXISTS attendance_corrections_tenant_or_platform_scope ON public.attendance_corrections;
DROP POLICY IF EXISTS attendance_corrections_self_or_platform ON public.attendance_corrections;
DROP POLICY IF EXISTS attendance_corrections_tenant_or_self ON public.attendance_corrections;
DROP POLICY IF EXISTS attendance_corrections_read_scope ON public.attendance_corrections;
DROP POLICY IF EXISTS attendance_corrections_write_scope ON public.attendance_corrections;
ALTER TABLE public.attendance_corrections NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.attendance_corrections DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS student_attendance_tenant_isolation ON public.student_attendance;
DROP POLICY IF EXISTS student_attendance_tenant_isolation_permissive ON public.student_attendance;
DROP POLICY IF EXISTS student_attendance_tenant_or_platform_scope ON public.student_attendance;
DROP POLICY IF EXISTS student_attendance_self_or_platform ON public.student_attendance;
DROP POLICY IF EXISTS student_attendance_tenant_or_self ON public.student_attendance;
DROP POLICY IF EXISTS student_attendance_read_scope ON public.student_attendance;
DROP POLICY IF EXISTS student_attendance_write_scope ON public.student_attendance;
ALTER TABLE public.student_attendance NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.student_attendance DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS attendance_sessions_tenant_isolation ON public.attendance_sessions;
DROP POLICY IF EXISTS attendance_sessions_tenant_isolation_permissive ON public.attendance_sessions;
DROP POLICY IF EXISTS attendance_sessions_tenant_or_platform_scope ON public.attendance_sessions;
DROP POLICY IF EXISTS attendance_sessions_self_or_platform ON public.attendance_sessions;
DROP POLICY IF EXISTS attendance_sessions_tenant_or_self ON public.attendance_sessions;
DROP POLICY IF EXISTS attendance_sessions_read_scope ON public.attendance_sessions;
DROP POLICY IF EXISTS attendance_sessions_write_scope ON public.attendance_sessions;
ALTER TABLE public.attendance_sessions NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.attendance_sessions DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS attendance_policies_tenant_isolation ON public.attendance_policies;
DROP POLICY IF EXISTS attendance_policies_tenant_isolation_permissive ON public.attendance_policies;
DROP POLICY IF EXISTS attendance_policies_tenant_or_platform_scope ON public.attendance_policies;
DROP POLICY IF EXISTS attendance_policies_self_or_platform ON public.attendance_policies;
DROP POLICY IF EXISTS attendance_policies_tenant_or_self ON public.attendance_policies;
DROP POLICY IF EXISTS attendance_policies_read_scope ON public.attendance_policies;
DROP POLICY IF EXISTS attendance_policies_write_scope ON public.attendance_policies;
ALTER TABLE public.attendance_policies NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.attendance_policies DISABLE ROW LEVEL SECURITY;

DROP TABLE attendance_corrections;

DROP TABLE attendance_policies;

DROP TABLE attendance_sync_logs;

DROP TABLE employee_attendance;

DROP TABLE student_attendance;

DROP TABLE attendance_devices;

DROP TABLE attendance_sessions;

DELETE FROM public.__ef_migrations_attendance
WHERE migration_id = '20261227212903_InitialAttendance';

COMMIT;


