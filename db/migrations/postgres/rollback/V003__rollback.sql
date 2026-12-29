-- Rollback V003: Reverts AcademicsDbContext + HrDbContext + StudentsDbContext + CrmDbContext


-- === Source: academics_down.sql ===
START TRANSACTION;
DROP POLICY IF EXISTS timetable_entries_tenant_isolation ON public.timetable_entries;
DROP POLICY IF EXISTS timetable_entries_tenant_isolation_permissive ON public.timetable_entries;
DROP POLICY IF EXISTS timetable_entries_tenant_or_platform_scope ON public.timetable_entries;
DROP POLICY IF EXISTS timetable_entries_self_or_platform ON public.timetable_entries;
DROP POLICY IF EXISTS timetable_entries_tenant_or_self ON public.timetable_entries;
DROP POLICY IF EXISTS timetable_entries_read_scope ON public.timetable_entries;
DROP POLICY IF EXISTS timetable_entries_write_scope ON public.timetable_entries;
ALTER TABLE public.timetable_entries NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.timetable_entries DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS timetable_periods_tenant_isolation ON public.timetable_periods;
DROP POLICY IF EXISTS timetable_periods_tenant_isolation_permissive ON public.timetable_periods;
DROP POLICY IF EXISTS timetable_periods_tenant_or_platform_scope ON public.timetable_periods;
DROP POLICY IF EXISTS timetable_periods_self_or_platform ON public.timetable_periods;
DROP POLICY IF EXISTS timetable_periods_tenant_or_self ON public.timetable_periods;
DROP POLICY IF EXISTS timetable_periods_read_scope ON public.timetable_periods;
DROP POLICY IF EXISTS timetable_periods_write_scope ON public.timetable_periods;
ALTER TABLE public.timetable_periods NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.timetable_periods DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS rooms_tenant_isolation ON public.rooms;
DROP POLICY IF EXISTS rooms_tenant_isolation_permissive ON public.rooms;
DROP POLICY IF EXISTS rooms_tenant_or_platform_scope ON public.rooms;
DROP POLICY IF EXISTS rooms_self_or_platform ON public.rooms;
DROP POLICY IF EXISTS rooms_tenant_or_self ON public.rooms;
DROP POLICY IF EXISTS rooms_read_scope ON public.rooms;
DROP POLICY IF EXISTS rooms_write_scope ON public.rooms;
ALTER TABLE public.rooms NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.rooms DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS teacher_assignments_tenant_isolation ON public.teacher_assignments;
DROP POLICY IF EXISTS teacher_assignments_tenant_isolation_permissive ON public.teacher_assignments;
DROP POLICY IF EXISTS teacher_assignments_tenant_or_platform_scope ON public.teacher_assignments;
DROP POLICY IF EXISTS teacher_assignments_self_or_platform ON public.teacher_assignments;
DROP POLICY IF EXISTS teacher_assignments_tenant_or_self ON public.teacher_assignments;
DROP POLICY IF EXISTS teacher_assignments_read_scope ON public.teacher_assignments;
DROP POLICY IF EXISTS teacher_assignments_write_scope ON public.teacher_assignments;
ALTER TABLE public.teacher_assignments NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.teacher_assignments DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS batch_subjects_tenant_isolation ON public.batch_subjects;
DROP POLICY IF EXISTS batch_subjects_tenant_isolation_permissive ON public.batch_subjects;
DROP POLICY IF EXISTS batch_subjects_tenant_or_platform_scope ON public.batch_subjects;
DROP POLICY IF EXISTS batch_subjects_self_or_platform ON public.batch_subjects;
DROP POLICY IF EXISTS batch_subjects_tenant_or_self ON public.batch_subjects;
DROP POLICY IF EXISTS batch_subjects_read_scope ON public.batch_subjects;
DROP POLICY IF EXISTS batch_subjects_write_scope ON public.batch_subjects;
ALTER TABLE public.batch_subjects NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.batch_subjects DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS class_subjects_tenant_isolation ON public.class_subjects;
DROP POLICY IF EXISTS class_subjects_tenant_isolation_permissive ON public.class_subjects;
DROP POLICY IF EXISTS class_subjects_tenant_or_platform_scope ON public.class_subjects;
DROP POLICY IF EXISTS class_subjects_self_or_platform ON public.class_subjects;
DROP POLICY IF EXISTS class_subjects_tenant_or_self ON public.class_subjects;
DROP POLICY IF EXISTS class_subjects_read_scope ON public.class_subjects;
DROP POLICY IF EXISTS class_subjects_write_scope ON public.class_subjects;
ALTER TABLE public.class_subjects NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.class_subjects DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS subjects_tenant_isolation ON public.subjects;
DROP POLICY IF EXISTS subjects_tenant_isolation_permissive ON public.subjects;
DROP POLICY IF EXISTS subjects_tenant_or_platform_scope ON public.subjects;
DROP POLICY IF EXISTS subjects_self_or_platform ON public.subjects;
DROP POLICY IF EXISTS subjects_tenant_or_self ON public.subjects;
DROP POLICY IF EXISTS subjects_read_scope ON public.subjects;
DROP POLICY IF EXISTS subjects_write_scope ON public.subjects;
ALTER TABLE public.subjects NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.subjects DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS batches_tenant_isolation ON public.batches;
DROP POLICY IF EXISTS batches_tenant_isolation_permissive ON public.batches;
DROP POLICY IF EXISTS batches_tenant_or_platform_scope ON public.batches;
DROP POLICY IF EXISTS batches_self_or_platform ON public.batches;
DROP POLICY IF EXISTS batches_tenant_or_self ON public.batches;
DROP POLICY IF EXISTS batches_read_scope ON public.batches;
DROP POLICY IF EXISTS batches_write_scope ON public.batches;
ALTER TABLE public.batches NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.batches DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS courses_tenant_isolation ON public.courses;
DROP POLICY IF EXISTS courses_tenant_isolation_permissive ON public.courses;
DROP POLICY IF EXISTS courses_tenant_or_platform_scope ON public.courses;
DROP POLICY IF EXISTS courses_self_or_platform ON public.courses;
DROP POLICY IF EXISTS courses_tenant_or_self ON public.courses;
DROP POLICY IF EXISTS courses_read_scope ON public.courses;
DROP POLICY IF EXISTS courses_write_scope ON public.courses;
ALTER TABLE public.courses NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.courses DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS sections_tenant_isolation ON public.sections;
DROP POLICY IF EXISTS sections_tenant_isolation_permissive ON public.sections;
DROP POLICY IF EXISTS sections_tenant_or_platform_scope ON public.sections;
DROP POLICY IF EXISTS sections_self_or_platform ON public.sections;
DROP POLICY IF EXISTS sections_tenant_or_self ON public.sections;
DROP POLICY IF EXISTS sections_read_scope ON public.sections;
DROP POLICY IF EXISTS sections_write_scope ON public.sections;
ALTER TABLE public.sections NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.sections DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS classes_tenant_isolation ON public.classes;
DROP POLICY IF EXISTS classes_tenant_isolation_permissive ON public.classes;
DROP POLICY IF EXISTS classes_tenant_or_platform_scope ON public.classes;
DROP POLICY IF EXISTS classes_self_or_platform ON public.classes;
DROP POLICY IF EXISTS classes_tenant_or_self ON public.classes;
DROP POLICY IF EXISTS classes_read_scope ON public.classes;
DROP POLICY IF EXISTS classes_write_scope ON public.classes;
ALTER TABLE public.classes NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.classes DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS academic_sessions_tenant_isolation ON public.academic_sessions;
DROP POLICY IF EXISTS academic_sessions_tenant_isolation_permissive ON public.academic_sessions;
DROP POLICY IF EXISTS academic_sessions_tenant_or_platform_scope ON public.academic_sessions;
DROP POLICY IF EXISTS academic_sessions_self_or_platform ON public.academic_sessions;
DROP POLICY IF EXISTS academic_sessions_tenant_or_self ON public.academic_sessions;
DROP POLICY IF EXISTS academic_sessions_read_scope ON public.academic_sessions;
DROP POLICY IF EXISTS academic_sessions_write_scope ON public.academic_sessions;
ALTER TABLE public.academic_sessions NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.academic_sessions DISABLE ROW LEVEL SECURITY;

DROP TABLE batch_subjects;

DROP TABLE class_subjects;

DROP TABLE teacher_assignments;

DROP TABLE timetable_entries;

DROP TABLE timetable_periods;

DROP TABLE batches;

DROP TABLE sections;

DROP TABLE rooms;

DROP TABLE subjects;

DROP TABLE courses;

DROP TABLE classes;

DROP TABLE academic_sessions;

DELETE FROM public.__ef_migrations_academics
WHERE migration_id = '20261227212333_InitialAcademics';

COMMIT;



-- === Source: hr_down.sql ===
START TRANSACTION;
DROP POLICY IF EXISTS employee_shift_assignments_tenant_isolation ON public.employee_shift_assignments;
DROP POLICY IF EXISTS employee_shift_assignments_tenant_isolation_permissive ON public.employee_shift_assignments;
DROP POLICY IF EXISTS employee_shift_assignments_tenant_or_platform_scope ON public.employee_shift_assignments;
DROP POLICY IF EXISTS employee_shift_assignments_self_or_platform ON public.employee_shift_assignments;
DROP POLICY IF EXISTS employee_shift_assignments_tenant_or_self ON public.employee_shift_assignments;
DROP POLICY IF EXISTS employee_shift_assignments_read_scope ON public.employee_shift_assignments;
DROP POLICY IF EXISTS employee_shift_assignments_write_scope ON public.employee_shift_assignments;
ALTER TABLE public.employee_shift_assignments NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.employee_shift_assignments DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS employee_shifts_tenant_isolation ON public.employee_shifts;
DROP POLICY IF EXISTS employee_shifts_tenant_isolation_permissive ON public.employee_shifts;
DROP POLICY IF EXISTS employee_shifts_tenant_or_platform_scope ON public.employee_shifts;
DROP POLICY IF EXISTS employee_shifts_self_or_platform ON public.employee_shifts;
DROP POLICY IF EXISTS employee_shifts_tenant_or_self ON public.employee_shifts;
DROP POLICY IF EXISTS employee_shifts_read_scope ON public.employee_shifts;
DROP POLICY IF EXISTS employee_shifts_write_scope ON public.employee_shifts;
ALTER TABLE public.employee_shifts NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.employee_shifts DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS employee_leaves_tenant_isolation ON public.employee_leaves;
DROP POLICY IF EXISTS employee_leaves_tenant_isolation_permissive ON public.employee_leaves;
DROP POLICY IF EXISTS employee_leaves_tenant_or_platform_scope ON public.employee_leaves;
DROP POLICY IF EXISTS employee_leaves_self_or_platform ON public.employee_leaves;
DROP POLICY IF EXISTS employee_leaves_tenant_or_self ON public.employee_leaves;
DROP POLICY IF EXISTS employee_leaves_read_scope ON public.employee_leaves;
DROP POLICY IF EXISTS employee_leaves_write_scope ON public.employee_leaves;
ALTER TABLE public.employee_leaves NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.employee_leaves DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS leave_balances_tenant_isolation ON public.leave_balances;
DROP POLICY IF EXISTS leave_balances_tenant_isolation_permissive ON public.leave_balances;
DROP POLICY IF EXISTS leave_balances_tenant_or_platform_scope ON public.leave_balances;
DROP POLICY IF EXISTS leave_balances_self_or_platform ON public.leave_balances;
DROP POLICY IF EXISTS leave_balances_tenant_or_self ON public.leave_balances;
DROP POLICY IF EXISTS leave_balances_read_scope ON public.leave_balances;
DROP POLICY IF EXISTS leave_balances_write_scope ON public.leave_balances;
ALTER TABLE public.leave_balances NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.leave_balances DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS leave_types_tenant_isolation ON public.leave_types;
DROP POLICY IF EXISTS leave_types_tenant_isolation_permissive ON public.leave_types;
DROP POLICY IF EXISTS leave_types_tenant_or_platform_scope ON public.leave_types;
DROP POLICY IF EXISTS leave_types_self_or_platform ON public.leave_types;
DROP POLICY IF EXISTS leave_types_tenant_or_self ON public.leave_types;
DROP POLICY IF EXISTS leave_types_read_scope ON public.leave_types;
DROP POLICY IF EXISTS leave_types_write_scope ON public.leave_types;
ALTER TABLE public.leave_types NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.leave_types DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS employee_separations_tenant_isolation ON public.employee_separations;
DROP POLICY IF EXISTS employee_separations_tenant_isolation_permissive ON public.employee_separations;
DROP POLICY IF EXISTS employee_separations_tenant_or_platform_scope ON public.employee_separations;
DROP POLICY IF EXISTS employee_separations_self_or_platform ON public.employee_separations;
DROP POLICY IF EXISTS employee_separations_tenant_or_self ON public.employee_separations;
DROP POLICY IF EXISTS employee_separations_read_scope ON public.employee_separations;
DROP POLICY IF EXISTS employee_separations_write_scope ON public.employee_separations;
ALTER TABLE public.employee_separations NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.employee_separations DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS employee_compensation_records_tenant_isolation ON public.employee_compensation_records;
DROP POLICY IF EXISTS employee_compensation_records_tenant_isolation_permissive ON public.employee_compensation_records;
DROP POLICY IF EXISTS employee_compensation_records_tenant_or_platform_scope ON public.employee_compensation_records;
DROP POLICY IF EXISTS employee_compensation_records_self_or_platform ON public.employee_compensation_records;
DROP POLICY IF EXISTS employee_compensation_records_tenant_or_self ON public.employee_compensation_records;
DROP POLICY IF EXISTS employee_compensation_records_read_scope ON public.employee_compensation_records;
DROP POLICY IF EXISTS employee_compensation_records_write_scope ON public.employee_compensation_records;
ALTER TABLE public.employee_compensation_records NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.employee_compensation_records DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS employee_documents_tenant_isolation ON public.employee_documents;
DROP POLICY IF EXISTS employee_documents_tenant_isolation_permissive ON public.employee_documents;
DROP POLICY IF EXISTS employee_documents_tenant_or_platform_scope ON public.employee_documents;
DROP POLICY IF EXISTS employee_documents_self_or_platform ON public.employee_documents;
DROP POLICY IF EXISTS employee_documents_tenant_or_self ON public.employee_documents;
DROP POLICY IF EXISTS employee_documents_read_scope ON public.employee_documents;
DROP POLICY IF EXISTS employee_documents_write_scope ON public.employee_documents;
ALTER TABLE public.employee_documents NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.employee_documents DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS employee_contracts_tenant_isolation ON public.employee_contracts;
DROP POLICY IF EXISTS employee_contracts_tenant_isolation_permissive ON public.employee_contracts;
DROP POLICY IF EXISTS employee_contracts_tenant_or_platform_scope ON public.employee_contracts;
DROP POLICY IF EXISTS employee_contracts_self_or_platform ON public.employee_contracts;
DROP POLICY IF EXISTS employee_contracts_tenant_or_self ON public.employee_contracts;
DROP POLICY IF EXISTS employee_contracts_read_scope ON public.employee_contracts;
DROP POLICY IF EXISTS employee_contracts_write_scope ON public.employee_contracts;
ALTER TABLE public.employee_contracts NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.employee_contracts DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS teacher_profiles_tenant_isolation ON public.teacher_profiles;
DROP POLICY IF EXISTS teacher_profiles_tenant_isolation_permissive ON public.teacher_profiles;
DROP POLICY IF EXISTS teacher_profiles_tenant_or_platform_scope ON public.teacher_profiles;
DROP POLICY IF EXISTS teacher_profiles_self_or_platform ON public.teacher_profiles;
DROP POLICY IF EXISTS teacher_profiles_tenant_or_self ON public.teacher_profiles;
DROP POLICY IF EXISTS teacher_profiles_read_scope ON public.teacher_profiles;
DROP POLICY IF EXISTS teacher_profiles_write_scope ON public.teacher_profiles;
ALTER TABLE public.teacher_profiles NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.teacher_profiles DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS employees_tenant_isolation ON public.employees;
DROP POLICY IF EXISTS employees_tenant_isolation_permissive ON public.employees;
DROP POLICY IF EXISTS employees_tenant_or_platform_scope ON public.employees;
DROP POLICY IF EXISTS employees_self_or_platform ON public.employees;
DROP POLICY IF EXISTS employees_tenant_or_self ON public.employees;
DROP POLICY IF EXISTS employees_read_scope ON public.employees;
DROP POLICY IF EXISTS employees_write_scope ON public.employees;
ALTER TABLE public.employees NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.employees DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS designations_tenant_isolation ON public.designations;
DROP POLICY IF EXISTS designations_tenant_isolation_permissive ON public.designations;
DROP POLICY IF EXISTS designations_tenant_or_platform_scope ON public.designations;
DROP POLICY IF EXISTS designations_self_or_platform ON public.designations;
DROP POLICY IF EXISTS designations_tenant_or_self ON public.designations;
DROP POLICY IF EXISTS designations_read_scope ON public.designations;
DROP POLICY IF EXISTS designations_write_scope ON public.designations;
ALTER TABLE public.designations NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.designations DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS departments_tenant_isolation ON public.departments;
DROP POLICY IF EXISTS departments_tenant_isolation_permissive ON public.departments;
DROP POLICY IF EXISTS departments_tenant_or_platform_scope ON public.departments;
DROP POLICY IF EXISTS departments_self_or_platform ON public.departments;
DROP POLICY IF EXISTS departments_tenant_or_self ON public.departments;
DROP POLICY IF EXISTS departments_read_scope ON public.departments;
DROP POLICY IF EXISTS departments_write_scope ON public.departments;
ALTER TABLE public.departments NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.departments DISABLE ROW LEVEL SECURITY;

DROP TABLE employee_compensation_records;

DROP TABLE employee_contracts;

DROP TABLE employee_documents;

DROP TABLE employee_leaves;

DROP TABLE employee_separations;

DROP TABLE employee_shift_assignments;

DROP TABLE leave_balances;

DROP TABLE teacher_profiles;

DROP TABLE employee_shifts;

DROP TABLE leave_types;

DROP TABLE employees;

DROP TABLE departments;

DROP TABLE designations;

DELETE FROM public.__ef_migrations_hr
WHERE migration_id = '20261227212321_InitialHr';

COMMIT;



-- === Source: students_down.sql ===
START TRANSACTION;
DROP POLICY IF EXISTS student_documents_tenant_isolation ON public.student_documents;
DROP POLICY IF EXISTS student_documents_tenant_isolation_permissive ON public.student_documents;
DROP POLICY IF EXISTS student_documents_tenant_or_platform_scope ON public.student_documents;
DROP POLICY IF EXISTS student_documents_self_or_platform ON public.student_documents;
DROP POLICY IF EXISTS student_documents_tenant_or_self ON public.student_documents;
DROP POLICY IF EXISTS student_documents_read_scope ON public.student_documents;
DROP POLICY IF EXISTS student_documents_write_scope ON public.student_documents;
ALTER TABLE public.student_documents NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.student_documents DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS student_notes_tenant_isolation ON public.student_notes;
DROP POLICY IF EXISTS student_notes_tenant_isolation_permissive ON public.student_notes;
DROP POLICY IF EXISTS student_notes_tenant_or_platform_scope ON public.student_notes;
DROP POLICY IF EXISTS student_notes_self_or_platform ON public.student_notes;
DROP POLICY IF EXISTS student_notes_tenant_or_self ON public.student_notes;
DROP POLICY IF EXISTS student_notes_read_scope ON public.student_notes;
DROP POLICY IF EXISTS student_notes_write_scope ON public.student_notes;
ALTER TABLE public.student_notes NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.student_notes DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS student_transfers_tenant_isolation ON public.student_transfers;
DROP POLICY IF EXISTS student_transfers_tenant_isolation_permissive ON public.student_transfers;
DROP POLICY IF EXISTS student_transfers_tenant_or_platform_scope ON public.student_transfers;
DROP POLICY IF EXISTS student_transfers_self_or_platform ON public.student_transfers;
DROP POLICY IF EXISTS student_transfers_tenant_or_self ON public.student_transfers;
DROP POLICY IF EXISTS student_transfers_read_scope ON public.student_transfers;
DROP POLICY IF EXISTS student_transfers_write_scope ON public.student_transfers;
ALTER TABLE public.student_transfers NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.student_transfers DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS enrollments_tenant_isolation ON public.enrollments;
DROP POLICY IF EXISTS enrollments_tenant_isolation_permissive ON public.enrollments;
DROP POLICY IF EXISTS enrollments_tenant_or_platform_scope ON public.enrollments;
DROP POLICY IF EXISTS enrollments_self_or_platform ON public.enrollments;
DROP POLICY IF EXISTS enrollments_tenant_or_self ON public.enrollments;
DROP POLICY IF EXISTS enrollments_read_scope ON public.enrollments;
DROP POLICY IF EXISTS enrollments_write_scope ON public.enrollments;
ALTER TABLE public.enrollments NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.enrollments DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS student_guardians_tenant_isolation ON public.student_guardians;
DROP POLICY IF EXISTS student_guardians_tenant_isolation_permissive ON public.student_guardians;
DROP POLICY IF EXISTS student_guardians_tenant_or_platform_scope ON public.student_guardians;
DROP POLICY IF EXISTS student_guardians_self_or_platform ON public.student_guardians;
DROP POLICY IF EXISTS student_guardians_tenant_or_self ON public.student_guardians;
DROP POLICY IF EXISTS student_guardians_read_scope ON public.student_guardians;
DROP POLICY IF EXISTS student_guardians_write_scope ON public.student_guardians;
ALTER TABLE public.student_guardians NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.student_guardians DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS guardians_tenant_isolation ON public.guardians;
DROP POLICY IF EXISTS guardians_tenant_isolation_permissive ON public.guardians;
DROP POLICY IF EXISTS guardians_tenant_or_platform_scope ON public.guardians;
DROP POLICY IF EXISTS guardians_self_or_platform ON public.guardians;
DROP POLICY IF EXISTS guardians_tenant_or_self ON public.guardians;
DROP POLICY IF EXISTS guardians_read_scope ON public.guardians;
DROP POLICY IF EXISTS guardians_write_scope ON public.guardians;
ALTER TABLE public.guardians NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.guardians DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS student_profiles_tenant_isolation ON public.student_profiles;
DROP POLICY IF EXISTS student_profiles_tenant_isolation_permissive ON public.student_profiles;
DROP POLICY IF EXISTS student_profiles_tenant_or_platform_scope ON public.student_profiles;
DROP POLICY IF EXISTS student_profiles_self_or_platform ON public.student_profiles;
DROP POLICY IF EXISTS student_profiles_tenant_or_self ON public.student_profiles;
DROP POLICY IF EXISTS student_profiles_read_scope ON public.student_profiles;
DROP POLICY IF EXISTS student_profiles_write_scope ON public.student_profiles;
ALTER TABLE public.student_profiles NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.student_profiles DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS students_tenant_isolation ON public.students;
DROP POLICY IF EXISTS students_tenant_isolation_permissive ON public.students;
DROP POLICY IF EXISTS students_tenant_or_platform_scope ON public.students;
DROP POLICY IF EXISTS students_self_or_platform ON public.students;
DROP POLICY IF EXISTS students_tenant_or_self ON public.students;
DROP POLICY IF EXISTS students_read_scope ON public.students;
DROP POLICY IF EXISTS students_write_scope ON public.students;
ALTER TABLE public.students NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.students DISABLE ROW LEVEL SECURITY;

DROP TABLE enrollments;

DROP TABLE student_documents;

DROP TABLE student_guardians;

DROP TABLE student_notes;

DROP TABLE student_profiles;

DROP TABLE student_transfers;

DROP TABLE guardians;

DROP TABLE students;

DELETE FROM public.__ef_migrations_students
WHERE migration_id = '20261227211623_InitialStudents';

COMMIT;



-- === Source: crm_down.sql ===
START TRANSACTION;
DROP POLICY IF EXISTS file_scan_results_tenant_isolation ON public.file_scan_results;
DROP POLICY IF EXISTS file_scan_results_tenant_isolation_permissive ON public.file_scan_results;
DROP POLICY IF EXISTS file_scan_results_tenant_or_platform_scope ON public.file_scan_results;
DROP POLICY IF EXISTS file_scan_results_self_or_platform ON public.file_scan_results;
DROP POLICY IF EXISTS file_scan_results_tenant_or_self ON public.file_scan_results;
DROP POLICY IF EXISTS file_scan_results_read_scope ON public.file_scan_results;
DROP POLICY IF EXISTS file_scan_results_write_scope ON public.file_scan_results;
ALTER TABLE public.file_scan_results NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.file_scan_results DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS admission_reviews_tenant_isolation ON public.admission_reviews;
DROP POLICY IF EXISTS admission_reviews_tenant_isolation_permissive ON public.admission_reviews;
DROP POLICY IF EXISTS admission_reviews_tenant_or_platform_scope ON public.admission_reviews;
DROP POLICY IF EXISTS admission_reviews_self_or_platform ON public.admission_reviews;
DROP POLICY IF EXISTS admission_reviews_tenant_or_self ON public.admission_reviews;
DROP POLICY IF EXISTS admission_reviews_read_scope ON public.admission_reviews;
DROP POLICY IF EXISTS admission_reviews_write_scope ON public.admission_reviews;
ALTER TABLE public.admission_reviews NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.admission_reviews DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS admission_documents_tenant_isolation ON public.admission_documents;
DROP POLICY IF EXISTS admission_documents_tenant_isolation_permissive ON public.admission_documents;
DROP POLICY IF EXISTS admission_documents_tenant_or_platform_scope ON public.admission_documents;
DROP POLICY IF EXISTS admission_documents_self_or_platform ON public.admission_documents;
DROP POLICY IF EXISTS admission_documents_tenant_or_self ON public.admission_documents;
DROP POLICY IF EXISTS admission_documents_read_scope ON public.admission_documents;
DROP POLICY IF EXISTS admission_documents_write_scope ON public.admission_documents;
ALTER TABLE public.admission_documents NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.admission_documents DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS admissions_tenant_isolation ON public.admissions;
DROP POLICY IF EXISTS admissions_tenant_isolation_permissive ON public.admissions;
DROP POLICY IF EXISTS admissions_tenant_or_platform_scope ON public.admissions;
DROP POLICY IF EXISTS admissions_self_or_platform ON public.admissions;
DROP POLICY IF EXISTS admissions_tenant_or_self ON public.admissions;
DROP POLICY IF EXISTS admissions_read_scope ON public.admissions;
DROP POLICY IF EXISTS admissions_write_scope ON public.admissions;
ALTER TABLE public.admissions NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.admissions DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS admission_checklist_templates_tenant_isolation ON public.admission_checklist_templates;
DROP POLICY IF EXISTS admission_checklist_templates_tenant_isolation_permissive ON public.admission_checklist_templates;
DROP POLICY IF EXISTS admission_checklist_templates_tenant_or_platform_scope ON public.admission_checklist_templates;
DROP POLICY IF EXISTS admission_checklist_templates_self_or_platform ON public.admission_checklist_templates;
DROP POLICY IF EXISTS admission_checklist_templates_tenant_or_self ON public.admission_checklist_templates;
DROP POLICY IF EXISTS admission_checklist_templates_read_scope ON public.admission_checklist_templates;
DROP POLICY IF EXISTS admission_checklist_templates_write_scope ON public.admission_checklist_templates;
ALTER TABLE public.admission_checklist_templates NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.admission_checklist_templates DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS demo_sessions_tenant_isolation ON public.demo_sessions;
DROP POLICY IF EXISTS demo_sessions_tenant_isolation_permissive ON public.demo_sessions;
DROP POLICY IF EXISTS demo_sessions_tenant_or_platform_scope ON public.demo_sessions;
DROP POLICY IF EXISTS demo_sessions_self_or_platform ON public.demo_sessions;
DROP POLICY IF EXISTS demo_sessions_tenant_or_self ON public.demo_sessions;
DROP POLICY IF EXISTS demo_sessions_read_scope ON public.demo_sessions;
DROP POLICY IF EXISTS demo_sessions_write_scope ON public.demo_sessions;
ALTER TABLE public.demo_sessions NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.demo_sessions DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS follow_ups_tenant_isolation ON public.follow_ups;
DROP POLICY IF EXISTS follow_ups_tenant_isolation_permissive ON public.follow_ups;
DROP POLICY IF EXISTS follow_ups_tenant_or_platform_scope ON public.follow_ups;
DROP POLICY IF EXISTS follow_ups_self_or_platform ON public.follow_ups;
DROP POLICY IF EXISTS follow_ups_tenant_or_self ON public.follow_ups;
DROP POLICY IF EXISTS follow_ups_read_scope ON public.follow_ups;
DROP POLICY IF EXISTS follow_ups_write_scope ON public.follow_ups;
ALTER TABLE public.follow_ups NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.follow_ups DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS leads_tenant_isolation ON public.leads;
DROP POLICY IF EXISTS leads_tenant_isolation_permissive ON public.leads;
DROP POLICY IF EXISTS leads_tenant_or_platform_scope ON public.leads;
DROP POLICY IF EXISTS leads_self_or_platform ON public.leads;
DROP POLICY IF EXISTS leads_tenant_or_self ON public.leads;
DROP POLICY IF EXISTS leads_read_scope ON public.leads;
DROP POLICY IF EXISTS leads_write_scope ON public.leads;
ALTER TABLE public.leads NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.leads DISABLE ROW LEVEL SECURITY;

DROP POLICY IF EXISTS lead_sources_tenant_isolation ON public.lead_sources;
DROP POLICY IF EXISTS lead_sources_tenant_isolation_permissive ON public.lead_sources;
DROP POLICY IF EXISTS lead_sources_tenant_or_platform_scope ON public.lead_sources;
DROP POLICY IF EXISTS lead_sources_self_or_platform ON public.lead_sources;
DROP POLICY IF EXISTS lead_sources_tenant_or_self ON public.lead_sources;
DROP POLICY IF EXISTS lead_sources_read_scope ON public.lead_sources;
DROP POLICY IF EXISTS lead_sources_write_scope ON public.lead_sources;
ALTER TABLE public.lead_sources NO FORCE ROW LEVEL SECURITY;
ALTER TABLE public.lead_sources DISABLE ROW LEVEL SECURITY;

DROP TABLE admission_checklist_templates;

DROP TABLE admission_documents;

DROP TABLE admission_reviews;

DROP TABLE demo_sessions;

DROP TABLE file_scan_results;

DROP TABLE follow_ups;

DROP TABLE admissions;

DROP TABLE leads;

DROP TABLE lead_sources;

DELETE FROM public.__ef_migrations_crm
WHERE migration_id = '20261227211612_InitialCrm';

COMMIT;


