# EduCare — Implementation Roadmap (R0 → R10)

Single source of truth: [`docs/SRS.md`](docs/SRS.md) and [`PROGRESS_MATRIX.md`](PROGRESS_MATRIX.md).

| Gate | Scope | Architecture |
|---|---|---|
| **R0** | Foundation, `backend/` modular monolith, 6 BuildingBlocks, 15 standalone runnable module shells, `HostComposition`, `EduCare.Api`, `EduCare.Worker`, Docker Compose + monitoring, `V001..V006` SQL migrations + rollbacks, CI/CD | Complete (live PG/Redis Testcontainers verification running) |
| **R1** | PlatformService + IdentityService (`FR-PLT-*`, `FR-IAM-*`, `SEC-IAM-*`, `SEC-TEN-*`, `ACC-001`, `ACC-002`, `ACC-013`) | Implemented (`FR-IAM-007` SSO & `SEC-IAM-004` mobile PKCE pending) |
| **R2** | AdmissionsService + StudentService + StorageService (`FR-ORG-*`, `FR-CRM-*`, `FR-ADM-*`, `FR-STU-*`, `ACC-003`, `ACC-005`) | Implemented |
| **R3** | HrService + AcademicService (`FR-HR-*`, `FR-ACD-*`, `FR-TT-*`) | Implemented |
| **R4** | AttendanceService (`FR-ATT-*`, `ACC-004`) | Implemented |
| **R5** | FinanceService + PayrollService (`FR-FEE-*`, `FR-PAY-*`, `FR-FIN-*`, `FR-PAYR-*`, `SEC-FIN-*`, `ACC-006`–`009`) | Implemented |
| **R6** | ExamService + LearningService (`FR-EXM-*`, `FR-LMS-*`, `FR-COA-*`, `FR-SCH-*`) | Implemented |
| **R7** | NotificationService + SignalR + Portals (`FR-COM-*`, `FR-PORT-*`, `SEC-CHILD-002`) | Implemented |
| **R8** | CampusService (`FR-CAMP-*`) | Implemented |
| **R9** | AnalyticsService + Workflows + Governed AI (`FR-DYN-*`, `FR-AUT-*`, `FR-REP-*`, `FR-AI-*`, `SEC-DLP-001`, `ACC-010`) | Implemented |
| **R10** | Hardening, ASVS L2, IR/Privacy runbook, backup/restore drills, k6 1k-session load test (`ACC-011`–`015`) | Implemented; staging drills & pentest required before prod |
