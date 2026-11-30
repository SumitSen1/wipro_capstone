import React, { useState, useEffect } from 'react';
import { 
  CheckCircle2, 
  AlertCircle, 
  RefreshCw, 
  Server, 
  ShieldCheck, 
  Layers, 
  Calendar, 
  Clock, 
  Database, 
  Users, 
  Check, 
  ExternalLink,
  Activity,
  Cpu
} from 'lucide-react';
import { checkBackendHealth } from './services/api';

export default function App() {
  const [healthData, setHealthData] = useState(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState(null);
  const [latency, setLatency] = useState(null);
  const [lastChecked, setLastChecked] = useState(null);

  const fetchHealth = async () => {
    setLoading(true);
    setError(null);
    const startTime = performance.now();
    try {
      const data = await checkBackendHealth();
      const endTime = performance.now();
      setLatency(Math.round(endTime - startTime));
      setHealthData(data);
      setLastChecked(new Date().toLocaleTimeString());
    } catch (err) {
      setError(err.message || 'Unable to communicate with ASP.NET Core backend.');
      setHealthData(null);
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    fetchHealth();
  }, []);

  return (
    <div className="min-h-screen bg-slate-50 text-slate-900 flex flex-col justify-between">
      {/* Top Navbar */}
      <header className="bg-white border-b border-slate-200 sticky top-0 z-50">
        <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 h-16 flex items-center justify-between">
          <div className="flex items-center space-x-3">
            <div className="w-10 h-10 rounded-xl bg-gradient-to-tr from-violet-600 to-indigo-600 flex items-center justify-center text-white shadow-md shadow-indigo-100">
              <Calendar className="w-5 h-5" />
            </div>
            <div>
              <span className="font-bold text-lg tracking-tight bg-gradient-to-r from-violet-700 to-indigo-600 bg-clip-text text-transparent">
                XYZ Events
              </span>
              <span className="ml-1.5 text-xs text-slate-400 font-medium px-2 py-0.5 bg-slate-100 rounded-full">
                Pvt. Ltd.
              </span>
            </div>
          </div>

          <div className="flex items-center space-x-3">
            <div className="hidden sm:flex items-center space-x-2 text-xs text-slate-500 bg-slate-100 px-3 py-1.5 rounded-lg border border-slate-200">
              <span className="w-2 h-2 rounded-full bg-emerald-500 animate-pulse"></span>
              <span className="font-medium">Wipro COE Capstone</span>
            </div>

            <div className="flex items-center">
              {loading ? (
                <span className="inline-flex items-center px-2.5 py-1 rounded-full text-xs font-semibold bg-amber-50 text-amber-700 border border-amber-200">
                  <RefreshCw className="w-3 h-3 mr-1 animate-spin" />
                  Checking API...
                </span>
              ) : healthData ? (
                <span className="inline-flex items-center px-2.5 py-1 rounded-full text-xs font-semibold bg-emerald-50 text-emerald-700 border border-emerald-200">
                  <span className="w-1.5 h-1.5 rounded-full bg-emerald-600 mr-1.5"></span>
                  Backend Connected
                </span>
              ) : (
                <span className="inline-flex items-center px-2.5 py-1 rounded-full text-xs font-semibold bg-rose-50 text-rose-700 border border-rose-200">
                  <AlertCircle className="w-3 h-3 mr-1" />
                  Backend Disconnected
                </span>
              )}
            </div>
          </div>
        </div>
      </header>

      {/* Main Content Area */}
      <main className="flex-1 max-w-7xl w-full mx-auto px-4 sm:px-6 lg:px-8 py-10">
        {/* Hero Section */}
        <div className="mb-10 text-center sm:text-left">
          <div className="inline-flex items-center space-x-2 px-3 py-1 rounded-full bg-violet-50 text-violet-700 border border-violet-100 text-xs font-medium mb-3">
            <Activity className="w-3.5 h-3.5" />
            <span>Phase 1 Verified: Environment, Clean Architecture & Connectivity</span>
          </div>
          <h1 className="text-3xl sm:text-4xl font-extrabold text-slate-900 tracking-tight">
            Event Management System
          </h1>
          <p className="mt-2 text-slate-600 max-w-2xl text-base sm:text-lg">
            A production-ready full-stack enterprise platform built with React, Vite, Tailwind CSS, 
            and ASP.NET Core 10 Web API following Clean Architecture principles.
          </p>
        </div>

        {/* Live Connectivity Diagnostic Card */}
        <div className="bg-white rounded-2xl border border-slate-200 shadow-sm overflow-hidden mb-10">
          <div className="p-6 sm:p-8">
            <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4 border-b border-slate-100 pb-6">
              <div className="flex items-start space-x-4">
                <div className={`p-3 rounded-xl ${healthData ? 'bg-emerald-50 text-emerald-600' : error ? 'bg-rose-50 text-rose-600' : 'bg-slate-50 text-slate-500'}`}>
                  <Server className="w-6 h-6" />
                </div>
                <div>
                  <h2 className="text-lg font-semibold text-slate-900">ASP.NET Core 10 API Health Check</h2>
                  <p className="text-sm text-slate-500 mt-0.5">
                    Endpoint: <code className="text-xs bg-slate-100 px-2 py-0.5 rounded text-violet-700 font-mono">GET /api/health</code>
                  </p>
                </div>
              </div>

              <div className="flex items-center space-x-3">
                <button
                  onClick={fetchHealth}
                  disabled={loading}
                  className="inline-flex items-center space-x-2 px-4 py-2 rounded-xl text-sm font-medium bg-slate-900 text-white hover:bg-slate-800 transition active:scale-95 disabled:opacity-50 cursor-pointer shadow-sm shadow-slate-200"
                >
                  <RefreshCw className={`w-4 h-4 ${loading ? 'animate-spin' : ''}`} />
                  <span>{loading ? 'Checking...' : 'Re-check Status'}</span>
                </button>
              </div>
            </div>

            {/* Diagnostic Metrics Grid */}
            <div className="mt-6">
              {loading && !healthData ? (
                <div className="py-12 flex flex-col items-center justify-center text-slate-400">
                  <RefreshCw className="w-8 h-8 animate-spin text-violet-600 mb-3" />
                  <p className="text-sm font-medium">Querying ASP.NET Core backend...</p>
                </div>
              ) : error ? (
                <div className="bg-rose-50 border border-rose-200 rounded-xl p-5 text-rose-800">
                  <div className="flex items-start space-x-3">
                    <AlertCircle className="w-5 h-5 text-rose-600 flex-shrink-0 mt-0.5" />
                    <div>
                      <h4 className="font-semibold text-sm">Backend Connectivity Error</h4>
                      <p className="text-xs text-rose-700 mt-1">{error}</p>
                      <p className="text-xs text-rose-600 mt-2">
                        Make sure your backend is running via: <code className="bg-rose-100 px-1 py-0.5 rounded font-mono">dotnet run --project backend/EventManagement.API</code>
                      </p>
                    </div>
                  </div>
                </div>
              ) : healthData ? (
                <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-4 gap-4">
                  <div className="bg-slate-50 rounded-xl p-4 border border-slate-100">
                    <div className="flex items-center justify-between text-xs font-medium text-slate-500 mb-1">
                      <span>API Status</span>
                      <CheckCircle2 className="w-4 h-4 text-emerald-500" />
                    </div>
                    <div className="text-xl font-bold text-emerald-600 flex items-center space-x-1.5">
                      <span>{healthData.status}</span>
                    </div>
                    <p className="text-xs text-slate-400 mt-1">200 OK Response</p>
                  </div>

                  <div className="bg-slate-50 rounded-xl p-4 border border-slate-100">
                    <div className="flex items-center justify-between text-xs font-medium text-slate-500 mb-1">
                      <span>Round-trip Latency</span>
                      <Activity className="w-4 h-4 text-violet-500" />
                    </div>
                    <div className="text-xl font-bold text-slate-800">
                      {latency} <span className="text-sm font-normal text-slate-500">ms</span>
                    </div>
                    <p className="text-xs text-slate-400 mt-1">Vite Proxy ↔ API</p>
                  </div>

                  <div className="bg-slate-50 rounded-xl p-4 border border-slate-100">
                    <div className="flex items-center justify-between text-xs font-medium text-slate-500 mb-1">
                      <span>Environment & Ver</span>
                      <Cpu className="w-4 h-4 text-indigo-500" />
                    </div>
                    <div className="text-xl font-bold text-slate-800">
                      .NET 10 <span className="text-xs font-medium px-1.5 py-0.5 bg-slate-200 rounded">{healthData.environment}</span>
                    </div>
                    <p className="text-xs text-slate-400 mt-1">Version: v{healthData.version}</p>
                  </div>

                  <div className="bg-slate-50 rounded-xl p-4 border border-slate-100">
                    <div className="flex items-center justify-between text-xs font-medium text-slate-500 mb-1">
                      <span>Server UTC Time</span>
                      <Clock className="w-4 h-4 text-amber-500" />
                    </div>
                    <div className="text-sm font-bold text-slate-800 truncate" title={healthData.timestampUtc}>
                      {new Date(healthData.timestampUtc).toLocaleTimeString()}
                    </div>
                    <p className="text-xs text-slate-400 mt-1">Last Checked: {lastChecked}</p>
                  </div>
                </div>
              ) : null}

              {healthData && (
                <div className="mt-4 p-4 rounded-xl bg-violet-50/60 border border-violet-100 text-xs text-violet-900 flex items-center justify-between">
                  <div className="flex items-center space-x-2">
                    <span className="font-semibold">Backend Service Message:</span>
                    <span className="text-violet-700">{healthData.message}</span>
                  </div>
                  <span className="hidden sm:inline-block text-violet-500 font-mono text-[11px]">{healthData.service}</span>
                </div>
              )}
            </div>
          </div>
        </div>

        {/* Clean Architecture Solution Blueprint */}
        <div className="grid grid-cols-1 lg:grid-cols-3 gap-6 mb-10">
          <div className="bg-white rounded-2xl border border-slate-200 p-6 shadow-sm">
            <div className="w-10 h-10 rounded-xl bg-violet-100 text-violet-600 flex items-center justify-center mb-4">
              <Layers className="w-5 h-5" />
            </div>
            <h3 className="font-semibold text-slate-900 text-base">Clean Architecture</h3>
            <p className="text-sm text-slate-500 mt-2 leading-relaxed">
              Strict separation of concerns across 5 modular projects:
            </p>
            <ul className="mt-4 space-y-2 text-xs text-slate-600">
              <li className="flex items-center space-x-2">
                <span className="w-1.5 h-1.5 rounded-full bg-violet-500"></span>
                <span><strong>EventManagement.Domain:</strong> Entities & Enums</span>
              </li>
              <li className="flex items-center space-x-2">
                <span className="w-1.5 h-1.5 rounded-full bg-indigo-500"></span>
                <span><strong>EventManagement.Application:</strong> DTOs & Services</span>
              </li>
              <li className="flex items-center space-x-2">
                <span className="w-1.5 h-1.5 rounded-full bg-blue-500"></span>
                <span><strong>EventManagement.Infrastructure:</strong> EF Core & DB</span>
              </li>
              <li className="flex items-center space-x-2">
                <span className="w-1.5 h-1.5 rounded-full bg-emerald-500"></span>
                <span><strong>EventManagement.API:</strong> REST Controllers & Auth</span>
              </li>
              <li className="flex items-center space-x-2">
                <span className="w-1.5 h-1.5 rounded-full bg-amber-500"></span>
                <span><strong>EventManagement.Tests:</strong> xUnit Integration Tests</span>
              </li>
            </ul>
          </div>

          <div className="bg-white rounded-2xl border border-slate-200 p-6 shadow-sm">
            <div className="w-10 h-10 rounded-xl bg-indigo-100 text-indigo-600 flex items-center justify-center mb-4">
              <ShieldCheck className="w-5 h-5" />
            </div>
            <h3 className="font-semibold text-slate-900 text-base">Enterprise Security Matrix</h3>
            <p className="text-sm text-slate-500 mt-2 leading-relaxed">
              Designed with 3-tier Role-Based Access Control:
            </p>
            <div className="mt-4 space-y-2.5">
              <div className="p-2.5 rounded-lg bg-slate-50 border border-slate-100 flex items-center justify-between text-xs">
                <span className="font-medium text-slate-700">Super Admin</span>
                <span className="text-[11px] bg-purple-100 text-purple-700 font-semibold px-2 py-0.5 rounded">Full Governance</span>
              </div>
              <div className="p-2.5 rounded-lg bg-slate-50 border border-slate-100 flex items-center justify-between text-xs">
                <span className="font-medium text-slate-700">Event Organiser</span>
                <span className="text-[11px] bg-blue-100 text-blue-700 font-semibold px-2 py-0.5 rounded">Events & Attendance</span>
              </div>
              <div className="p-2.5 rounded-lg bg-slate-50 border border-slate-100 flex items-center justify-between text-xs">
                <span className="font-medium text-slate-700">Participant</span>
                <span className="text-[11px] bg-emerald-100 text-emerald-700 font-semibold px-2 py-0.5 rounded">Booking & Waitlist</span>
              </div>
            </div>
          </div>

          <div className="bg-white rounded-2xl border border-slate-200 p-6 shadow-sm">
            <div className="w-10 h-10 rounded-xl bg-emerald-100 text-emerald-600 flex items-center justify-center mb-4">
              <Database className="w-5 h-5" />
            </div>
            <h3 className="font-semibold text-slate-900 text-base">Upcoming Next Phase</h3>
            <p className="text-sm text-slate-500 mt-2 leading-relaxed">
              Ready for Database & Authentication implementation:
            </p>
            <div className="mt-4 space-y-2 text-xs text-slate-600">
              <div className="flex items-center space-x-2 text-emerald-600 font-medium">
                <Check className="w-4 h-4" />
                <span>Phase 1: Environment & Project Setup (Done)</span>
              </div>
              <div className="flex items-center space-x-2 text-slate-700 font-medium">
                <div className="w-4 h-4 rounded-full border-2 border-indigo-500 flex items-center justify-center">
                  <div className="w-1.5 h-1.5 rounded-full bg-indigo-500"></div>
                </div>
                <span>Phase 2: Entity Framework Core, SQL Server & Identity</span>
              </div>
              <div className="flex items-center space-x-2 text-slate-400">
                <div className="w-4 h-4 rounded-full border border-slate-300"></div>
                <span>Phase 3: Event Engine, Waitlist Logic & Transactions</span>
              </div>
              <div className="flex items-center space-x-2 text-slate-400">
                <div className="w-4 h-4 rounded-full border border-slate-300"></div>
                <span>Phase 4: Full React SaaS Dashboard & Portals</span>
              </div>
            </div>
          </div>
        </div>
      </main>

      {/* Footer */}
      <footer className="bg-white border-t border-slate-200 py-6">
        <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 flex flex-col sm:flex-row items-center justify-between text-xs text-slate-500 gap-2">
          <p>© {new Date().getFullYear()} XYZ Events Pvt. Ltd. — Wipro COE .NET Full Stack Capstone Project</p>
          <div className="flex items-center space-x-4">
            <span>ASP.NET Core 10 Web API</span>
            <span>•</span>
            <span>React + Vite</span>
            <span>•</span>
            <span>Tailwind CSS</span>
          </div>
        </div>
      </footer>
    </div>
  );
}
