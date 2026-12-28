# WorkSphere – Employee Management System

WorkSphere is a full-stack Employee Management System designed to simplify and centralize HR operations. It provides tools for managing employees, departments, attendance, payroll, performance reviews, recruitment, onboarding, and offboarding through a modern web interface.

The application is built using **ASP.NET Core Web API, React, Entity Framework Core, and Microsoft SQL Server**.

## Features

### 1. Dashboard & Analytics
- Overview of employee and HR statistics.
- Department distribution charts.
- Leave analytics and recent activity.
- Dashboard data refresh.

### 2. Employee Management
- Create, view, update, and manage employee records.
- Search and department-based filtering.
- Pagination.
- Employee account linking.

### 3. Department Management
- Create and manage departments.
- View department employee counts.
- Prevent deletion of departments with assigned employees.

### 4. Authentication & Authorization
- JWT-based authentication.
- ASP.NET Core Identity.
- Role-based access control.
- Admin, HR, and Employee roles.
- Protected API endpoints.

### 5. Leave Management
- Submit and manage leave requests.
- Approve or reject requests.
- Track leave request statuses.
- Employee self-service leave management.

### 6. Attendance Management
- Employee check-in and check-out.
- Automatic Present and Late status calculation.
- Manual absence marking.
- Attendance history and reports.
- Pakistan timezone support.

### 7. Payroll Management
- Generate monthly payroll records.
- Calculate salary components.
- Edit unpaid payroll records.
- Mark payroll as paid.
- Generate and print payslips.
- Employee self-service payslip access.

### 8. Performance Management
- Create and manage review cycles.
- Create and update performance reviews.
- Publish employee performance reviews.
- Employee self-service performance history.

### 9. Recruitment Management
- Create and manage job vacancies.
- Review candidate applications.
- Track application statuses.
- Schedule and manage interviews.
- Upload and download candidate resumes.

### 10. Public Career Portal
- Publicly accessible job listings.
- Search and filter vacancies.
- View vacancy details.
- Submit job applications.
- Upload PDF, DOC, and DOCX resumes.

### 11. Employee Onboarding & Offboarding
- Create employee onboarding records.
- Assign tasks to HR, IT, and other responsible teams.
- Track task completion and progress.
- Manage employee offboarding.
- Track clearance tasks and asset returns.
- Record exit interview notes.

### 12. Notifications
- Notifications for leave submissions.
- Notifications for leave decisions.
- Unread notification counter.
- Mark individual or all notifications as read.

### 13. Advanced Audit Logs
- Record successful authentication events and persisted changes across HR modules.
- Filter audit history by user, action, entity, search text, and date range.
- Review before/after values for selected non-sensitive fields.
- Restrict audit history access to Admin and HR roles.

### 14. Expense Management and Reimbursement
- Submit, edit, resubmit, track, and cancel employee expense claims.
- Upload authorized PDF, JPG, JPEG, and PNG receipt files.
- Use category receipt requirements and optional maximum amounts.
- Route claims through Admin/HR review, with rejection and information-request workflows.
- Record reimbursement payments as full or partial payments.
- Restrict payment processing to Admin and Finance roles.
- Generate monthly, department, category, and employee expense reports.
- Export expense report data as CSV.
- Integrate expense notifications and audit history with existing WorkSphere services.

## Screenshots

### Application Overview

![Landing Page](Screenshots/Landing%20Page.png)

![Login Page](Screenshots/Login%20Page.png)

![Dashboard](Screenshots/Dashboard.png)

### Employee & Department Management

![Employees](Screenshots/Employees.png)

![Departments](Screenshots/Departments.png)

![Account Registration](Screenshots/Account%20Registration.png)

### Attendance Management

![Attendance Management](Screenshots/Attendance%20Managment.png)

![Employee Attendance](Screenshots/Employee%20Attendance.png)

![Attendance Reports 1](Screenshots/Attendance%20Reports%201.png)

![Attendance Reports 2](Screenshots/Attendance%20Reports%202.png)

### Leave Management

![Leave Management](Screenshots/Leaves%20Managment.png)

### Payroll Management

![Payroll Management](Screenshots/Payroll%20Management.png)

![Employee Payslips](Screenshots/Employee%20Payslips.png)

### Performance Management

![Performance Management](Screenshots/Performance%20Management.png)

![Employee Performance](Screenshots/Employee%20Performance.png)

### Recruitment Management

![Recruitment Management](Screenshots/Recruitment%20Management.png)

### Onboarding & Offboarding

![Onboarding and Offboarding](Screenshots/Onboarding%20and%20Offboarding.png)

## Technology Stack

### Backend
- C#
- ASP.NET Core Web API (.NET 10)
- Entity Framework Core
- ASP.NET Core Identity
- JWT Authentication
- Swagger / OpenAPI

### Frontend
- React
- Vite
- JavaScript
- Axios
- React Router
- Recharts
- Lucide React
- CSS

### Database
- Microsoft SQL Server
- Entity Framework Core Migrations

### Development Tools
- Visual Studio Code
- SQL Server Management Studio
- Git and GitHub
- Postman

## Project Architecture

```text
WorkSphere/
│
├── WorkSphere.Api/
│   ├── Controllers/
│   ├── Data/
│   ├── DTOs/
│   ├── Models/
│   ├── Services/
│   ├── Migrations/
│   ├── App_Data/
│   ├── Program.cs
│   └── appsettings.json
│
├── worksphere.client/
│   ├── public/
│   ├── src/
│   │   ├── components/
│   │   ├── context/
│   │   ├── pages/
│   │   ├── services/
│   │   ├── App.jsx
│   │   └── App.css
│   └── package.json
│
├── Screenshots/
├── .gitignore
└── README.md
```

Audit log data is written to the `AuditLogs` table through the existing
`AppDbContext` save flow and is committed with the domain changes it describes.
The API is read-only for clients (`GET /api/AuditLogs`, `GET
/api/AuditLogs/{id}`, and `GET /api/AuditLogs/filters`) and requires an Admin or
HR JWT role. Sensitive fields such as employee contact and compensation data,
candidate details, review comments, and payroll amounts are excluded from
before/after snapshots.

## Getting Started

### Prerequisites

Install the following:

- .NET 10 SDK
- Node.js and npm
- Microsoft SQL Server
- SQL Server Management Studio (recommended)
- Git

### 1. Clone the Repository

```bash
git clone YOUR_GITHUB_REPOSITORY_URL
cd WorkSphere
```

### 2. Configure the Backend

Navigate to the API directory:

```bash
cd WorkSphere.Api
```

Restore dependencies:

```bash
dotnet restore
```

Initialize User Secrets if they are not already configured:

```bash
dotnet user-secrets init
```

Configure your SQL Server connection string:

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Database=WorkSphereDB;Trusted_Connection=True;TrustServerCertificate=True;"
```

Set a secure JWT signing key and initial administrator credentials using User Secrets:

```bash
dotnet user-secrets set "Jwt:Key" "YOUR_SECURE_RANDOM_JWT_KEY"
dotnet user-secrets set "AdminSeed:Email" "YOUR_ADMIN_EMAIL"
dotnet user-secrets set "AdminSeed:Password" "YOUR_STRONG_ADMIN_PASSWORD"
```

**Important:** Replace the example values with your own development credentials. Never commit actual secrets to GitHub.

### 3. Create and Update the Database

Make sure SQL Server is running.

Apply the existing Entity Framework Core migrations:

```bash
dotnet ef database update
```

If the EF Core CLI is not installed:

```bash
dotnet tool install --global dotnet-ef
```

### 4. Run the Backend

```bash
dotnet run
```

The frontend API configuration expects the backend at:

```text
http://localhost:5172
```

If your backend uses a different port, update the API base URL in the frontend configuration.

Swagger can be accessed at the backend's Swagger URL when running in Development.

### 5. Configure and Run the Frontend

Open another terminal:

```bash
cd worksphere.client
```

Install dependencies:

```bash
npm install
```

Start the React development server:

```bash
npm run dev
```

Open:

```text
http://localhost:5173
```

## Expense Management

### Roles
- **Employee:** Create drafts, submit expenses, upload receipts, view own claims, resubmit information requests, and cancel eligible claims.
- **HR/Admin:** Review submitted claims, approve or reject claims, request additional information, and view reports.
- **Finance/Admin:** View approved reimbursements, record full or partial payments, and view reimbursement history.

### Expense Lifecycle
`Draft -> Submitted -> UnderReview -> Approved -> PaymentPending -> PartiallyPaid/Paid`

Employees may also move eligible claims to `MoreInformationRequired`, `Cancelled`, or `Rejected`.
Status transitions are validated centrally by `ExpenseWorkflowService`; only approved claims can receive reimbursement payments.

### Receipt Storage
Configure receipt uploads in `appsettings.json` or environment-specific configuration:

```json
"FileUpload": {
  "ExpenseFolder": "App_Data/ExpenseReceipts",
  "ExpenseMaxFileSizeMB": 5
}
```

Receipt files must be PDF, JPG, JPEG, or PNG. The API verifies file signatures and serves files through authorized download endpoints.

### Expense API Areas
- Expense CRUD and submission: `/api/Expense`
- Categories: `/api/Expense/categories`
- Approval queue and history: `/api/Expense/approvals`, `/api/Expense/{id}/approval-history`
- Approval actions: `/api/Expense/{id}/approve`, `/api/Expense/{id}/reject`, `/api/Expense/{id}/request-info`
- Attachments: `/api/Expense/{id}/attachments`, `/api/Expense/attachments/{attachmentId}`
- Payments: `/api/Expense/payments`, `/api/Expense/{id}/payments`
- Reports: `/api/Expense/reports/summary`, `/monthly`, `/department`, `/category`, `/employee`
- CSV export: `/api/Expense/reports/export/csv`

### Database Migration
The expense migration is stored at `WorkSphere.Api/Migrations/20261218141830_AddExpenseManagement.cs`.
It creates expense, category, attachment, approval, and payment tables, indexes, restricted financial relationships, and default categories.
Do not apply a migration to the production database until it has been reviewed and approved.

### Testing

Backend workflow tests are located in `WorkSphere.Api.Tests` and cover status transitions, editable states, and payment balance rules.

```bash
dotnet restore
dotnet test C:\WorkSphere\WorkSphere.Api.Tests\WorkSphere.Api.Tests.csproj
dotnet build C:\WorkSphere\WorkSphere.Api\WorkSphere.Api.csproj
npm run build --prefix C:\WorkSphere\worksphere.client
```

## Shift Scheduling & Workforce Management

### Roles & Permissions
- **Employee:** View own daily/weekly/monthly shifts (`My Shifts`), manage own recurring and date-specific availability, submit/cancel shift swap requests (targeted or open), respond to incoming swaps, and submit/cancel schedule change requests.
- **HR / Admin:** Full shift template management, individual and bulk/recurring shift assignment, conflict inspection and audited overrides, roster calendar, staffing requirements & coverage monitoring, swap/change approvals, overtime review, scheduling reports, and CSV exports.
- **Finance:** Read-only access to overtime records, monthly approved overtime payroll reference summary, and overtime report / CSV export.

### Database Entities & Migration
The additive migration is stored at `WorkSphere.Api/Migrations/20261221161310_AddShiftScheduling.cs` (prepared for review; **not applied automatically**). It adds:
- `ShiftTemplates`, `ShiftAssignments`, `ShiftSwapRequests`, `ShiftChangeRequests`, `EmployeeAvailabilities`, `OvertimeRecords`, and `StaffingRequirements`
- Filtered unique indexes preventing duplicate active template assignments per employee/date and duplicate overtime records per attendance
- `RowVersion` concurrency tokens on `ShiftAssignments` and `ShiftSwapRequests`
- `DeleteBehavior.Restrict` on all foreign keys to preserve historical records

### Lifecycles & Workflows
- **Shift Assignment Status:** `Scheduled -> Confirmed -> InProgress -> Completed` (or `Cancelled` / `Missed`). Completed and cancelled shifts cannot be modified or deleted.
- **Conflict Detection:** Hard-blocks `PAST_DATE`, `DUPLICATE_ASSIGNMENT`, and `OVERLAPPING_SHIFT`. Flags `EMPLOYEE_OFFBOARDED`, `APPROVED_LEAVE`, and `INSUFFICIENT_REST` as critical (overridable only when configured, with a mandatory reason logged to `AuditLogs`). Displays warnings for `OUTSIDE_AVAILABILITY`, `WEEKLY_HOURS_EXCEEDED`, and `STAFFING_SHORTAGE`.
- **Shift Swap Workflow:** Employee submits targeted or open swap → peer optionally accepts/declines → Admin/HR approves inside an `IsolationLevel.Serializable` transaction after re-validating conflicts and approved leave on both legs → assignments swap atomically while preserving department coverage. Self-approval is blocked.

### Attendance & Payroll Integration
- **Attendance:** `POST /api/Attendance/check-in` evaluates arrival against the employee's active shift + configured grace period (falling back to the legacy `09:00 + 10 min` rule when unscheduled). `PUT /api/Attendance/check-out` supports overnight shifts crossing midnight within `OvernightCheckoutWindowHours`. `POST /api/Attendance/mark-absent` respects approved leave, rest days, and active shift windows.
- **Payroll (Read-Only):** Existing `PayrollController` formulas and historical payslips are untouched. Only **approved** overtime hours are aggregated in `GET /api/ShiftScheduling/overtime/payroll-summary` for Finance/HR reference.

### Configuration (`appsettings.json`)
```json
"ShiftScheduling": {
  "TimeZoneId": "Pakistan Standard Time",
  "GracePeriodMinutes": 10,
  "EarlyDepartureGraceMinutes": 10,
  "MinimumRestHoursBetweenShifts": 11,
  "MaxWeeklyScheduledHours": 48,
  "OvertimeThresholdMinutes": 15,
  "OvernightCheckoutWindowHours": 16,
  "AllowConflictOverride": true
}
```

### API Endpoints (`/api/ShiftScheduling`)
- **Templates:** `GET/POST /templates`, `GET/PUT/DELETE /templates/{id}`, `PATCH /templates/{id}/status`
- **Assignments & Conflicts:** `GET/POST /assignments`, `GET/PUT/DELETE /assignments/{id}`, `POST /assignments/{id}/cancel`, `POST /assignments/bulk/preview`, `POST /assignments/bulk`, `POST /conflicts/check`
- **Roster & Coverage:** `GET /roster`, `GET/POST /staffing-requirements`, `PUT/DELETE /staffing-requirements/{id}`, `GET /coverage`
- **Employee Self-Service & Availability:** `GET /my-shifts`, `GET /my-shifts/upcoming`, `GET /my-shifts/{id}`, `GET /colleagues/eligible`, `GET /availability`, `GET /availability/my`, `POST /availability`, `PUT/DELETE /availability/{id}`
- **Swaps & Changes:** `GET/POST /swap-requests`, `GET /swap-requests/{id}`, `POST /swap-requests/{id}/respond|approve|reject|cancel`, `GET/POST /change-requests`, `POST /change-requests/{id}/approve|reject|cancel`
- **Attendance & Overtime:** `GET /attendance-comparison`, `GET /overtime`, `POST /overtime/generate`, `POST /overtime/{id}/approve|reject`, `GET /overtime/payroll-summary`
- **Reports & Export:** `GET /reports/summary`, `GET /reports/coverage`, `GET /reports/attendance`, `GET /reports/overtime`, `GET /reports/export/csv`

### Notifications & Audit Logs
Reuses WorkSphere's existing `NotificationService` (post-commit with failure isolation) and `AppDbContext` automatic auditing plus explicit `SchedulingOverride`, `BulkAssigned`, and `Deactivated` entries in `AuditLogs`.

## Security Notes

- Sensitive configuration is managed through .NET User Secrets during development.
- JWT signing keys and administrator credentials should never be committed.
- Candidate resumes and uploaded documents are excluded from version control.
- Configure production secrets through a secure environment-specific configuration provider.
- Use HTTPS and appropriate access controls when deploying.

## Future Improvements

Potential future enhancements include:

- Automated email notifications.
- Advanced payroll tax and deduction calculations.
- Employee document management.
- Configurable leave policies and holiday calendars.
- Cloud deployment and automated CI/CD.
- More advanced HR analytics.

## Author

**WorkSphere – Employee Management System**

Developed as a full-stack software engineering portfolio project.
