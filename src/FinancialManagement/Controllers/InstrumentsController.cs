using FinancialManagement.Models;
using FinancialManagement.Services;
using Microsoft.AspNetCore.Mvc;

namespace FinancialManagement.Controllers;

public class InstrumentsController(InstrumentsService instrumentsService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var vm = await instrumentsService.GetIndexAsync();
        return View(vm);
    }

    [HttpGet]
    public IActionResult Create() => View(new Instrument());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Instrument model)
    {
        if (!ModelState.IsValid) return View(model);
        await instrumentsService.CreateAsync(model);
        TempData["Success"] = $"Strumento {model.Ticker} aggiunto.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var instrument = await instrumentsService.FindAsync(id);
        if (instrument is null) return NotFound();
        return View(instrument);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Instrument model)
    {
        if (id != model.Id) return BadRequest();
        if (!ModelState.IsValid) return View(model);
        if (!await instrumentsService.UpdateAsync(model)) return NotFound();
        TempData["Success"] = $"Strumento {model.Ticker.Trim().ToUpperInvariant()} aggiornato.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var instrument = await instrumentsService.DeleteAsync(id);
        if (instrument is null) return NotFound();
        TempData["Success"] = $"Strumento {instrument.Ticker} eliminato.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var vm = await instrumentsService.GetDetailsAsync(id);
        if (vm is null) return NotFound();
        return View(vm);
    }
}
