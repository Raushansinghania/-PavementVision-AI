# PavementVision AI — Faculty Database Demonstration Guide (SSMS) & Viva Q&A

This guide walks you step by step through demonstrating your **PavementVisionAIDb** database in **SQL Server Management Studio (SSMS)** to your college faculty, followed by concise B.Tech CSE viva questions and answers.

---

## Part 1: Step-by-Step SSMS Demonstration Guide

### Step 1: Ensure SQL Server LocalDB Is Running
Your project uses **SQL Server LocalDB** (`(localdb)\MSSQLLocalDB`). If you have already started the ASP.NET Core app (or Visual Studio), LocalDB starts automatically. If needed, you can start it from PowerShell:
```powershell
sqllocaldb start MSSQLLocalDB
```

### Step 2: Open SQL Server Management Studio (SSMS)
1. Press the **Windows** key, search for **SQL Server Management Studio** (SSMS), and open it.
2. In the **Connect to Server** dialog, enter these exact settings from `PavementVisionAI/appsettings.json`:
   - **Server type**: `Database Engine`
   - **Server name**: `(localdb)\MSSQLLocalDB`
   - **Authentication**: `Windows Authentication`
   - **Encryption / Trust Server Certificate** *(SSMS 20+)*: If prompted about SSL/encryption, check **Trust server certificate** (matching `TrustServerCertificate=True` in `appsettings.json`) or select `Optional` encryption.
3. Click **Connect**.

### Step 3: Expand the Project Database & Tables
1. In **Object Explorer** (left panel), expand **Databases**.
2. Locate and expand **`PavementVisionAIDb`**.
3. Expand the **Tables** folder (`dbo.*`). You will see all **17 tables**, including:
   - **Core Project Tables**: `dbo.Roads`, `dbo.Inspections`, `dbo.RoadImages`, `dbo.PavementAssessments`, `dbo.DamageDetections`, `dbo.AssessmentReports`, `dbo.Notifications`, `dbo.AuditLogs`, `dbo.AssessmentSettings`
   - **Identity & Migration Tables**: `dbo.ApplicationUsers`, `dbo.AspNetRoles`, `dbo.AspNetUserRoles`, `dbo.AspNetRoleClaims`, `dbo.AspNetUserClaims`, `dbo.AspNetUserLogins`, `dbo.AspNetUserTokens`, `dbo.__EFMigrationsHistory`

### Step 4: View Table Records Directly in SSMS
1. Right-click **`dbo.Roads`** → click **Select Top 1000 Rows** to show faculty the monitored corridors (`HWY-101`, `ART-204`, `COL-312`, `LOC-409`, `RUR-518`, etc.).
2. Repeat on **`dbo.PavementAssessments`** and **`dbo.DamageDetections`** to show condition scores, pothole/crack counts, bounding boxes (`BBoxX`, `BBoxY`, `BBoxWidth`, `BBoxHeight`), confidence scores, and `AnalysisMode`.
3. *(Tip for Faculty)*: Never open `PasswordHash` from `dbo.ApplicationUsers` unnecessarily during the demo—instead use Query #2 in `Database_Demo_Queries.sql` which cleanly selects `FullName`, `Email`, `Department`, `JobTitle`, and `AssignedRole`.

### Step 5: Execute the Prepared Demo SQL Queries
1. In SSMS, press **`Ctrl + O`** (or **File → Open → File...**).
2. Browse to `Documentation\Database_Demo_Queries.sql` inside your project folder and open it.
3. Confirm the database dropdown in the SSMS toolbar is set to **`PavementVisionAIDb`** (or keep `USE PavementVisionAIDb;` at the top).
4. Highlight any single query (e.g., Query 1 through Query 12) and press **`F5`** (or click **Execute**) to run it and explain the result grid to your faculty:
   - **Queries 1–6**: Show real records across Roads, Users (with Roles), Inspections, Assessments, DamageDetections, and Notifications.
   - **Queries 7–9**: Show aggregate KPI counts (Total Roads, Total Inspections, Total Potholes & Cracks) backing the Dashboard.
   - **Queries 10–11**: Demonstrate multi-table `INNER JOIN`s across `Roads → Inspections → RoadImages → PavementAssessments → ApplicationUsers`.
   - **Query 12**: Show SQL Server's live foreign key constraint metadata (`sys.foreign_keys`).

### Step 6: Show the Entity Relationship Diagram (ERD) in SSMS
1. Inside Object Explorer under **`PavementVisionAIDb`**, right-click **Database Diagrams**.
   - *(First time only)* If SSMS asks *"This database does not have one or more of the support objects required to use database diagramming. Do you wish to create them?"*, click **Yes**.
2. Right-click **Database Diagrams** → **New Database Diagram**.
3. Hold `Ctrl` and select these core tables:
   `ApplicationUsers`, `Roads`, `Inspections`, `RoadImages`, `PavementAssessments`, `DamageDetections`, `AssessmentReports`, `Notifications`, `AuditLogs`
4. Click **Add**, then **Close**. SSMS automatically draws the live foreign-key lines between all tables!
5. *(Alternative)* You can also show the Mermaid ERD inside `Documentation\DATABASE_DOCUMENTATION.md` (rendered in VS Code / Markdown preview).

### Step 7: How to Explain the Relationships to Your Faculty (30-Second Walkthrough)
Point to the diagram from top to bottom and trace one inspection lifecycle:
1. **"One User (`ApplicationUsers`) creates Roads, conducts Inspections, uploads RoadImages, and generates AssessmentReports."**
2. **"One Road (`Roads`) has many Inspections and many RoadImages over time—that is how we track road deterioration history across dates."**
3. **"Each Inspection (`Inspections`) contains uploaded RoadImages (`RoadImages`), which store the file paths to the original and annotated photos saved in `wwwroot/uploads/`."**
4. **"When the Python OpenCV/YOLO service analyzes a `RoadImage`, it creates a `PavementAssessment` record with the overall condition score (`0–100`), category (`Good/Moderate/Poor/Critical`), and child `DamageDetections` rows for every pothole or crack bounding box."**
5. **"From a `PavementAssessment`, engineers can generate a PDF stored as an `AssessmentReport`, receive `Notifications` for critical conditions, and every edit or manual override is logged in `AuditLogs`."**

---

## Part 2: Viva Questions & Simple Answers (B.Tech CSE)

### 1. Which database did you use?
We used **Microsoft SQL Server** (specifically SQL Server LocalDB `(localdb)\MSSQLLocalDB` during development) with the database named **`PavementVisionAIDb`**.

### 2. Why did you use SQL Server?
SQL Server integrates natively with **ASP.NET Core MVC** and **Entity Framework Core**, supports strong relational integrity with foreign keys and unique constraints, handles decimal precision cleanly for condition scores and confidence values, and works seamlessly with ASP.NET Core Identity for role-based security (`Administrator`, `RoadInspector`, `Viewer`).

### 3. What is a primary key?
A **primary key** is a column (or set of columns) that uniquely identifies every row in a table and cannot be `NULL` or duplicated. For example, `Id` (`int` identity) is the primary key in `Roads`, `Inspections`, and `PavementAssessments`, while `Id` (`nvarchar(450)`) is the primary key in `ApplicationUsers`.

### 4. What is a foreign key?
A **foreign key** is a column in a child table that points to the primary key of a parent table to enforce a valid link between records. For example, `Inspections.RoadId` is a foreign key referencing `Roads.Id`, ensuring an inspection cannot be saved for a road that does not exist.

### 5. What is a database relationship?
A **database relationship** defines how tables are connected using primary and foreign keys. In our project:
- **One-to-Many**: One `Road` has many `Inspections`; one `PavementAssessment` has many `DamageDetections`.
- **Many-to-Many**: Users (`ApplicationUsers`) and Roles (`AspNetRoles`) are linked via the junction table `AspNetUserRoles`.

### 6. What is Entity Framework Core?
**Entity Framework Core (EF Core)** is Microsoft's Object-Relational Mapper (ORM) for .NET. It lets us write C# classes (`Models/`) and LINQ queries instead of manually writing boilerplate ADO.NET SQL everywhere, and it automatically maps C# objects to SQL Server tables and rows.

### 7. What is DbContext?
`DbContext` (our **`ApplicationDbContext`** class in `Data/ApplicationDbContext.cs`) is the main bridge between our C# application and SQL Server. It manages the database connection, exposes `DbSet<T>` properties representing tables, applies relationship rules and soft-delete filters in `OnModelCreating`, and saves changes via `SaveChangesAsync()`.

### 8. What are migrations?
**Migrations** are version-controlled C# snapshots of schema changes (`Migrations/20261125093531_InitialCreate.cs`). Whenever we add or modify a C# model, EF Core generates a migration that creates or alters the SQL Server tables and records the applied migration in `__EFMigrationsHistory`.

### 9. What is CRUD?
**CRUD** stands for **Create, Read, Update, and Delete**—the four basic database operations:
- **Create**: Adding a new road (`RoadsController.Create`), uploading photos, or saving an assessment.
- **Read**: Viewing the Dashboard, Road list, Assessment Details, or History.
- **Update**: Editing road details, marking notifications read, or applying an engineer manual review override.
- **Delete**: Soft-deleting a road (`IsDeleted = 1`) via `RoadService.SoftDeleteRoadAsync` so historical audit data is preserved safely.

### 10. How does ASP.NET Core connect to SQL Server?
The connection string (`DefaultConnection`) is stored in `appsettings.json`. In `Program.cs`, `builder.Services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer(connectionString))` configures EF Core to connect to `(localdb)\MSSQLLocalDB` using Windows Authentication (`Trusted_Connection=True`), and Dependency Injection injects `ApplicationDbContext` into our services.

### 11. Where are uploaded road photographs stored?
Actual image files are **not** stored as large binary BLOBs inside SQL Server. Instead, validated `JPG`/`JPEG`/`PNG` files are saved on disk under `wwwroot/uploads/originals/` and AI-annotated copies under `wwwroot/uploads/annotated/`, while SQL Server (`RoadImages` table) stores their metadata (`RelativeFilePath`, `AnnotatedFilePath`, width, height, file size, and status). Direct access to `/uploads` is also protected by authentication middleware in `Program.cs`.

### 12. How are assessment results stored?
Each analyzed road image creates one row in **`PavementAssessments`** (storing `ConditionScore`, `ConditionCategory`, `OverallSeverity`, `PotholeCount`, `CrackCount`, `AnalysisMode`, `IsVerifiedAI`, `ModelName`, `Summary`, `Recommendations`, and manual review fields) plus child rows in **`DamageDetections`** (storing each defect's `Category`, `Confidence`, `Severity`, and pixel bounding box `BBoxX, BBoxY, BBoxWidth, BBoxHeight`).

### 13. How do you maintain data integrity?
We maintain data integrity through:
1. **Primary Keys & Foreign Keys** across all 17 tables (`DeleteBehavior.Restrict` on core history tables to avoid accidental data loss, `Cascade` on `DamageDetections`).
2. **Unique Indexes** on `Roads.RoadCode`, `Inspections.InspectionCode`, and `AssessmentReports.ReportCode`.
3. **Model & Server-Side Validation** (`[Required]`, `[StringLength]`, `[Range]`, and ImageSharp binary header verification for uploads).
4. **Soft Deletes (`IsDeleted`)** and **Audit Logging (`AuditLogs`)** so edits and deletions are traceable.

### 14. What is an Entity Relationship Diagram?
An **Entity Relationship Diagram (ERD)** is a visual blueprint of a database showing all tables (entities), their columns/keys, and the lines (relationships and cardinality such as one-to-many) connecting them. It helps developers and reviewers understand how data flows through the system at a glance.
