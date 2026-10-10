// Numeri scritti a mano: accetta sia il punto sia la virgola come separatore decimale (113.85 e 113,85).
// Con entrambi, l'ultimo è il decimale e l'altro separa le migliaia. Restituisce NaN se non è un numero.
function parseDecimal(value) {
    let text = String(value ?? '').trim();
    const lastDot = text.lastIndexOf('.');
    const lastComma = text.lastIndexOf(',');
    if (lastDot >= 0 && lastComma >= 0)
        text = text.split(lastDot > lastComma ? ',' : '.').join('');
    text = text.replace(',', '.');
    return /^-?(\d+\.?\d*|\.\d+)$/.test(text) ? parseFloat(text) : NaN;
}

// Numero da mostrare in un campo: virgola decimale, come nel resto dell'app.
function formatDecimal(number, digits) {
    return number.toFixed(digits).replace('.', ',');
}
