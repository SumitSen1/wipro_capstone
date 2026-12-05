# Event Management System – XYZ Events Pvt. Ltd.

[![.NET Version](https://img.shields.io/badge/.NET-10.0%20LTS-purple.svg)](https://dotnet.microsoft.com/)
[![React Version](https://img.shields.io/badge/React-18.3-blue.svg)](https://react.dev/)
[![Tailwind CSS](https://img.shields.io/badge/Tailwind-3.4-38bdf8.svg)](https://tailwindcss.com/)
[![License](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)

An enterprise-grade, full-stack **Event Management Platform** developed for **XYZ Events Pvt. Ltd.** as part of the **Wipro COE .NET Full Stack Capstone Project**.

---

## 1. Project Overview

XYZ Events Pvt. Ltd. conducts:
- Technical Conferences
- Workshops & Hackathons
- Webinars & Internal Training Programs
- Cultural Events

This application replaces traditional, fragmented Excel- and email-based workflows with a centralized, automated platform addressing:
- Prevention of duplicate active bookings
- Real-time seat allocation and concurrency control
- Automated waitlist management and FIFO seat promotion
- Secure ASP.NET Core Identity authentication and Role-Based Access Control (RBAC)
- Modern SaaS UI with real-time analytics and attendance tracking

---

## 2. Solution Architecture

The backend follows **Clean Architecture** principles to ensure strict separation of concerns, maintainability, and testability:

```
EventManagementSystem/
├── backend/
│   ├── EventManagementSystem.slnx
│   │
│   ├── EventManagement.Domain/             # Entities, Enums, Business Rules (No external deps)
│   │   ├── Entities/
│   │   └── Enums/
│   │
│   ├── EventManagement.Application/        # DTOs, Service Interfaces, Business Logic
│   │   ├── DTOs/
│   │   ├── Interfaces/
│   │   └── Services/
│   │
│   ├── EventManagement.Infrastructure/     # EF Core DbContext, Repositories, Migrations
│   │   ├── Data/
│   │   ├── Repositories/
│   │   └── Migrations/
│   ├── EventManagement.Infrastructure.SqlServerMigrations/ # Azure SQL/SQL Server migrations
│   │
│   ├── EventManagement.API/                # REST Controllers, Middleware, Auth, Program.cs
│   │   ├── Controllers/
│   │   │   └── HealthController.cs
│   │   ├── Middleware/
│   │   └── Program.cs
│   │
│   └── EventManagement.Tests/              # xUnit Unit & Integration Tests
│
├── frontend/                               # React + Vite + Tailwind CSS Single-Page Application
│   ├── src/
│   │   ├── assets/
│   │   ├── components/
│   │   ├── context/
│   │   ├── hooks/
│   │   ├── layouts/
│   │   ├── pages/
│   │   ├── services/
│   │   │   └── api.js                     # Axios client with interceptors
│   │   ├── App.jsx                        # Diagnostic & Health Dashboard
│   │   ├── index.css                      # Tailwind styling
│   │   └── main.jsx
│   ├── index.html
│   ├── package.json
│   ├── tailwind.config.js
│   └── vite.config.js                     # Vite proxy to backend API
│
├── docs/                                   # Architectural and API documentation
├── .gitignore
└── README.md
```

Production database configuration, provider-specific migrations, Azure SQL security,
backup, and restore guidance is documented in [docs/production-database.md](docs/production-database.md).

---

## 3. Technology Stack

- **Backend:** C#, ASP.NET Core Web API (.NET 10 LTS), Entity Framework Core
- **Frontend:** React 18, Vite, Tailwind CSS, Axios, Lucide React, Recharts
- **Architecture:** Clean Architecture, Repository Pattern, Dependency Injection
- **Testing:** xUnit
- **Target Database:** SQL Server / Azure SQL with EF Core Migrations

---

## 4. How to Run Locally

### Prerequisites
- [.NET 10.0 SDK](https://dotnet.microsoft.com/download)
- [Node.js (v18+) and npm](https://nodejs.org/)
- Git

### Step 1: Clone and Inspect
```bash
git clone <repository-url>
cd wipro_capstone
```

### Step 2: Run the ASP.NET Core Backend
Open a terminal and navigate to the backend directory:
```bash
cd backend
dotnet restore
dotnet build
dotnet run --project EventManagement.API --launch-profile http
```
The API starts listening at:
- **Base URL:** `http://localhost:5000`
- **Health Check Endpoint:** `http://localhost:5000/api/health`

### Step 3: Run the React Frontend
In a separate terminal, navigate to the frontend directory:
```bash
cd frontend
npm install
npm run dev
```
The frontend dev server starts at:
- **URL:** `http://localhost:5173`

Open `http://localhost:5173` in your browser. The live dashboard will automatically query the backend health check and display green connectivity status along with round-trip latency and server diagnostics.

### Step 4: Run Backend Unit Tests
```bash
cd backend
dotnet test
```

For the production Super Admin password recovery procedure, see [docs/super-admin-password-recovery.md](docs/super-admin-password-recovery.md).
For one-time Super Admin provisioning, see [docs/super-admin-provisioning.md](docs/super-admin-provisioning.md).
For one-time Super Admin password rotation, see [docs/super-admin-password-rotation.md](docs/super-admin-password-rotation.md).

---

## 5. Development Phases

- [x] **Phase 1:** Environment Inspection, Solution Scaffolding (Clean Architecture), Health Check API, and React Frontend Integration
- [ ] **Phase 2:** Database Design, EF Core DbContext, Migrations, ASP.NET Core Identity & JWT Authentication
- [ ] **Phase 3:** Event Management, Concurrency Handling, Waitlist Engine & Booking Logic
- [ ] **Phase 4:** Super Admin, Event Organiser & Participant SaaS Portals
- [ ] **Phase 5:** Reports, Analytics, Attendance Tracking & Notifications
- [ ] **Phase 6:** GitHub Actions CI/CD Pipeline & Azure Deployment Preparation
