using FinancialManagement.Services;
using FinancialManagement.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace FinancialManagement.Controllers;

public class TradesController(TradesService tradesService, TradeImportService importService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string filter = "all", string ticker = "")
    {
        var vm = await tradesService.GetIndexAsync(filter, ticker);
        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? instrumentId)
    {
        var vm = await tradesService.GetFormViewModelAsync(preSelectInstrumentId: instrumentId);
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(TradeFormViewModel vm)
    {
        if (!ModelState.IsValid)
        {
            var refreshed = await tradesService.GetFormViewModelAsync(preSelectInstrumentId: vm.Trade.InstrumentId);
            vm.Instruments = refreshed.Instruments;
            return View(vm);
        }
        await tradesService.CreateAsync(vm.Trade);
        TempData["Success"] = "Trade registrato.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> HistoricalPrice(int instrumentId, DateOnly date)
    {
        var close = await tradesService.GetHistoricalCloseAsync(instrumentId, date);
        return close is { } c
            ? Json(new { found = true, price = c.Close, date = c.Date.ToString("dd/MM/yyyy") })
            : Json(new { found = false });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var vm = await tradesService.GetFormViewModelAsync(tradeId: id);
        if (vm.Trade.Id == 0) return NotFound();
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, TradeFormViewModel vm)
    {
        if (id != vm.Trade.Id) return BadRequest();
        if (!ModelState.IsValid)
        {
            var refreshed = await tradesService.GetFormViewModelAsync(tradeId: id);
            vm.Instruments = refreshed.Instruments;
            return View(vm);
        }
        await tradesService.UpdateAsync(vm.Trade);
        TempData["Success"] = "Trade aggiornato.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var trade = await tradesService.DeleteAsync(id);
        if (trade is null) return NotFound();
        TempData["Success"] = "Trade eliminato.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public IActionResult Import() => View(importService.Start());

    // Anteprima: legge il CSV e mostra cosa verrebbe importato, senza salvare niente.
    [HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(10_000_000)]
    public async Task<IActionResult> Import(IFormFile? file)
    {
        if (file is null || file.Length == 0)
        {
            var empty = importService.Start();
            empty.Error = "Scegli il file CSV con le operazioni.";
            return View(empty);
        }

        await using var stream = file.OpenReadStream();
        var vm = await importService.PreviewAsync(stream, file.FileName);
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ImportFromFolder(string? name) =>
        View(nameof(Import), await importService.PreviewFromFolderAsync(name));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ImportConfirm(TradeImportConfirmRequest request)
    {
        var (added, feesUpdated, deletedFile) = await importService.ConfirmAsync(request);
        var message = added == 1 ? "1 trade importato." : $"{added} trade importati.";
        if (feesUpdated > 0) message += feesUpdated == 1 ? " Commissioni aggiunte a 1 trade." : $" Commissioni aggiunte a {feesUpdated} trade.";
        if (deletedFile is not null) message += $" File {deletedFile} cancellato.";
        TempData["Success"] = message;
        return RedirectToAction(nameof(Index));
    }
}
