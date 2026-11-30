var builder = WebApplication.CreateBuilder(args);

// ==========================================
// 1. Dependency Injection / Service Registration
// ==========================================

// Add Controller support for RESTful endpoints
builder.Services.AddControllers();

// Configure OpenAPI (Swagger documentation in .NET 10)
builder.Services.AddOpenApi();

// Configure Cross-Origin Resource Sharing (CORS)
// This allows the React Vite frontend running on localhost:5173 to access this API
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.WithOrigins(
                "http://localhost:5173", 
                "http://127.0.0.1:5173",
                "http://localhost:3000")
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

var app = builder.Build();

// ==========================================
// 2. HTTP Request Pipeline / Middleware Setup
// ==========================================

// In development mode, expose the OpenAPI endpoint
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Enable CORS using our configured policy
app.UseCors("AllowFrontend");

// Map controller endpoints (like /api/health)
app.MapControllers();

app.Run();
