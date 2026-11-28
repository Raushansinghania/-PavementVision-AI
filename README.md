# PavementVision AI — Automatic Assessment of Pavement Condition Based on Road Photographs

PavementVision AI is a full-stack **ASP.NET Core MVC (.NET 10 LTS)**, **Entity Framework Core**, **Microsoft SQL Server**, and **Python OpenCV / YOLO** web platform for automated road pavement inspection, defect detection, condition scoring, historical deterioration tracking, and PDF report generation.

---

## 1. Key Features

- **Role-Based Access Control (ASP.NET Core Identity)**
  - **Administrator**: Full analytics dashboard, user & role management, road CRUD, configurable scoring weights, audit logs, and system settings.
  - **Road Inspector**: Register/login, add & edit roads, drag-and-drop multi-photo upload, trigger AI/OpenCV detection, review/override assessments, and generate PDF inspection reports.
  - **Viewer**: Read-only access to approved road records, assessment results, condition history, and PDF reports.
- **Database-Driven Analytics Dashboard**
  - Top KPI cards (Total Roads, Inspections, Images Analysed, Potholes, Cracks, Critical Roads) and 5 interactive **Chart.js** visualizations backed directly by SQL Server.
- **Road Management & Condition History**
  - Search, filter by location and road type, view road-level assessment history, compare two inspection dates side-by-side, and identify deteriorating roads.
- **Secure Road Photograph Upload**
  - Drag-and-drop multi-file intake (`JPG`, `JPEG`, `PNG`), client-side previews, server-side binary header validation (`ImageSharp`), unique safe filenames stored under `wwwroot/uploads/`, and authenticated access control on `/uploads`.
- **AI / Computer Vision Defect Detection (`MLService`)**
  - Python **FastAPI + OpenCV** microservice (`MLService/app.py`) supporting trained **YOLO** weights (`MLService/models/pavement_yolo.pt`) when provided.
  - Transparent mode labeling: clearly distinguishes **Verified YOLO AI** (`YOLO_MODEL`) from **Experimental OpenCV Heuristic Analysis** (`OPENCV_EXPERIMENTAL`) and **Offline Demo Fallback** (`DemoFallback`).
  - Identifies 6 defect categories: `Pothole`, `LongitudinalCrack`, `TransverseCrack`, `AlligatorCrack`, `SurfaceDeterioration`, and `RoadPatch`.
- **Configurable Condition Assessment Engine & Manual Engineering Review**
  - Configurable category penalty weights, affected area multiplier, and thresholds (`GOOD: 80–100`, `MODERATE: 60–79`, `POOR: 40–59`, `CRITICAL: 0–39`).
  - Note: Thresholds are configurable project evaluation criteria and do not claim to represent an official road engineering standard.
  - Engineers can review and override scores with full audit trail logging (`AuditLogs`).
- **Executive PDF Inspection Reports (`QuestPDF`)**
  - Generates downloadable PDF reports containing project logo, road & inspector metadata, original and annotated photographs, defect breakdown table, severity analysis, recommendations, and timestamps.
- **Automated Alerts & Notifications**
  - Generates alerts for critical road conditions, high-severity damage, newly detected potholes, failed processing, and pending reviews.

---

## 2. Project Structure

```text
Int 402/
├── PavementVisionAI.slnx
├── global.json
├── README.md
├── PavementVisionAI/
│   ├── Controllers/          # MVC & API controllers
│   ├── Data/                 # ApplicationDbContext, AppRoles, DbInitializer
│   ├── Interfaces/           # Service abstractions
│   ├── Migrations/           # EF Core SQL Server migrations
│   ├── MLService/            # Python FastAPI + OpenCV / YOLO service
│   │   ├── app.py
│   │   ├── requirements.txt
│   │   └── models/
│   ├── Models/               # SQL Server entities & enums
│   ├── Services/             # Business logic, CV client, PDF generator
│   ├── ViewModels/           # Strongly typed MVC view models
│   ├── Views/                # Razor UI views (Bootstrap 5 + Chart.js)
│   ├── wwwroot/              # Static assets, CSS, JS, logo, uploads/
│   ├── App_Data/Reports/     # Generated PDF inspection reports
│   ├── appsettings.json
│   └── Program.cs
└── PavementVisionAI.Tests/   # Automated xUnit integration & service tests
```

---

## 3. Prerequisites

- **.NET 10 SDK** (or Visual Studio 2022 / newer supporting .NET LTS)
- **Microsoft SQL Server LocalDB** or **SQL Server Express**
- **Python 3.10+** (for the OpenCV/YOLO computer vision microservice)

---

## 4. Database Configuration & Migrations

The default connection string in `PavementVisionAI/appsettings.json` uses SQL Server LocalDB:

```json
"ConnectionStrings": {
  "DefaultConnection": "Server=(localdb)\\MSSQLLocalDB;Database=PavementVisionAIDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True"
}
```

To use **SQL Server Express** instead, update `DefaultConnection` to:

```json
"Server=.\\SQLEXPRESS;Database=PavementVisionAIDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True"
```

Apply EF Core migrations:

```powershell
cd PavementVisionAI
dotnet ef database update
```

On first startup, `DbInitializer.SeedAsync` automatically applies pending migrations, creates the roles (`Administrator`, `RoadInspector`, `Viewer`), seeds demo accounts, and populates baseline road inspection records.

---

## 5. Running the Application

### Step 1: Start the Python Computer Vision Service (`MLService`)

```powershell
cd PavementVisionAI\MLService
pip install -r requirements.txt
uvicorn app:app --host 127.0.0.1 --port 8001
```

Health endpoint: `http://127.0.0.1:8001/health`

> **Integrating a Trained YOLO Model:** Place your trained `.pt` weights at `PavementVisionAI/MLService/models/pavement_yolo.pt`, uncomment `ultralytics` in `requirements.txt`, install it, and restart `uvicorn`. The service automatically switches to `YOLO_MODEL` (`is_verified_ai = true`).

### Step 2: Run the ASP.NET Core MVC Web Application

```powershell
cd PavementVisionAI
dotnet run
```

Open the URL printed in the console (for example `http://localhost:5270` or `https://localhost:7085`).

---

## 6. Default Seeded Accounts

| Role | Email | Password |
| :--- | :--- | :--- |
| **Administrator** | `admin@pavementvision.ai` | `Admin@12345` |
| **Road Inspector** | `inspector@pavementvision.ai` | `Inspector@12345` |
| **Viewer** | `viewer@pavementvision.ai` | `Viewer@12345` |

---

## 7. Running Automated Tests

```powershell
dotnet test
```
