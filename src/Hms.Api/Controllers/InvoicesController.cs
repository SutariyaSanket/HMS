using System.Security.Claims;
using Hms.Api.Dtos;
using Hms.Api.Models;
using Hms.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hms.Api.Controllers;

[ApiController]
[Route("api/invoices")]
public class InvoicesController : ControllerBase
{
    private readonly InvoiceService _invoiceService;

    public InvoicesController(InvoiceService invoiceService)
    {
        _invoiceService = invoiceService;
    }

    [HttpGet]
    [Authorize(Roles = Roles.Admin + "," + Roles.Receptionist + "," + Roles.Patient)]
    public async Task<ActionResult<PagedResult<InvoiceDto>>> ListAsync(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var result = await _invoiceService.ListAsync(
            CurrentUser(),
            Paging.NormalizePage(page),
            Paging.NormalizePageSize(pageSize));

        return Ok(result);
    }

    [HttpGet("{id}")]
    [Authorize(Roles = Roles.Admin + "," + Roles.Receptionist + "," + Roles.Patient)]
    public async Task<ActionResult<InvoiceDto>> GetByIdAsync(string id)
    {
        var invoice = await _invoiceService.GetByIdAsync(CurrentUser(), id);

        return Ok(invoice);
    }

    [HttpPost]
    [Authorize(Roles = Roles.Admin + "," + Roles.Receptionist)]
    public async Task<ActionResult<InvoiceDto>> CreateAsync(
        [FromBody] CreateInvoiceRequest request)
    {
        var invoice = await _invoiceService.CreateAsync(CurrentUser(), request);

        return StatusCode(201, invoice);
    }

    [HttpPut("{id}")]
    [Authorize(Roles = Roles.Admin + "," + Roles.Receptionist)]
    public async Task<ActionResult<InvoiceDto>> UpdateAsync(
        string id,
        [FromBody] UpdateInvoiceRequest request)
    {
        var invoice = await _invoiceService.UpdateAsync(CurrentUser(), id, request);

        return Ok(invoice);
    }

    [HttpPatch("{id}/pay")]
    [Authorize(Roles = Roles.Admin + "," + Roles.Receptionist)]
    public async Task<ActionResult<InvoiceDto>> PayAsync(
        string id,
        [FromBody] PayInvoiceRequest request)
    {
        var invoice = await _invoiceService.PayAsync(CurrentUser(), id, request);

        return Ok(invoice);
    }

    [HttpPatch("{id}/cancel")]
    [Authorize(Roles = Roles.Admin + "," + Roles.Receptionist)]
    public async Task<ActionResult<InvoiceDto>> CancelAsync(string id)
    {
        var invoice = await _invoiceService.CancelAsync(CurrentUser(), id);

        return Ok(invoice);
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = Roles.Admin + "," + Roles.Receptionist)]
    public async Task<IActionResult> DeleteAsync(string id)
    {
        await _invoiceService.DeleteAsync(CurrentUser(), id);

        return NoContent();
    }

    private CurrentUser CurrentUser() => new(
        User.FindFirstValue(ClaimTypes.NameIdentifier),
        User.FindFirstValue(ClaimTypes.Role));
}
