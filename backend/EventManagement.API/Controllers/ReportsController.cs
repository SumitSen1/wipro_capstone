using EventManagement.Application.DTOs.Reports;
using EventManagement.Application.Interfaces;
using EventManagement.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventManagement.API.Controllers;

[ApiController]
[Authorize(Roles = UserRoles.SuperAdmin)]
[Route("api/reports")]
public class ReportsController : ControllerBase
{
    private readonly IReportingService _reportingService;

    public ReportsController(IReportingService reportingService)
    {
        _reportingService = reportingService;
    }

    [HttpGet("events")]
    public async Task<IActionResult> GetEventAggregate([FromQuery] ReportQueryParameters parameters)
    {
        return Ok(await _reportingService.GetEventAggregateAsync(parameters));
    }

    [HttpGet("attendance")]
    public async Task<IActionResult> GetAttendanceAggregate([FromQuery] ReportQueryParameters parameters)
    {
        return Ok(await _reportingService.GetAttendanceAggregateAsync(parameters));
    }
}
