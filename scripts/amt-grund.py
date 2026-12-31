"""Writes wwwroot/nr/amt-grund.css: the part of the shared style sheets the public pages need, and nothing else.

Run it after a change to nullradix.css, weitere.css, the text rules of app.css or ReconnectModal.razor.css:
    python scripts/amt-grund.py
VisitorStyleScanTests fails while the file holds a rule its sources no longer have.
"""
import re
from pathlib import Path

WEB = Path(__file__).resolve().parent.parent / "NOOSE-Website"
TARGET = WEB / "wwwroot" / "nr" / "amt-grund.css"

# classes and ids the public pages write; a rule that names anything else stays out
NAMES = set("""
nr calm kopf marke nav navzeile zeile-1 zeile-2 an kopf-rechts suchknopf nur-amt nur-handy baum
buehne vorn schwarm labels lab r l o u neben still mittig mitte aktiv zahl-gross uhr uhr-feld leiste
kapitel start seite anker mittel klein kern lead muted small alias visually-hidden zitat
fakten lang taten knopf zwei leise weiter wichtig ja alarm nummer eintraege eintrag t m s mehr werte leer
feld gruppe hoch um zeig arten umlegen wahlfeld auswahlliste rubrik schalter macher lesen lesetext gross gross-bild gross-titel gross-fuss gross-zu
verschluesselt schleier dokument-html inhalt
noose-kasten noose-kasten-hinweis noose-kasten-warnung noose-kasten-info noose-bildtext
ql-align-center ql-align-right ql-align-justify ql-table-wrapper ql-table-cell-inner
noose-toc-2 noose-toc-3
mud-overlay mud-overlay-dialog mud-overlay-scrim mud-dialog mud-dialog-fullscreen mud-dialog-title mud-dialog-content
mud-dialog-actions mud-typography mud-snackbar mud-snackbar-content-message mud-dialog-no-side-padding mud-button-close
noose-nachbild noose-dialog-lang mud-dialog-width-full mud-dialog-width-md mud-dialog-width-lg
mud-dialog-width-xl mud-dialog-width-xxl mud-snackbar-location-bottom-left mud-snackbar-location-bottom-center
mud-snackbar-location-bottom-right
""".split()) | {f"ql-indent-{i}" for i in range(1, 9)}


FRAMES = ("@keyframes auf", "@keyframes schalter-lauf", "@keyframes schalter-spritzer")


def rules(css, context=""):
    """(context, selectors, body) in order; comments are left behind"""
    css = re.sub(r"/\*.*?\*/", "", css, flags=re.S)
    at = 0
    while (start := css.find("{", at)) >= 0:
        depth, end = 1, start + 1
        while depth:
            depth += {"{": 1, "}": -1}.get(css[end], 0)
            end += 1
        head, body = " ".join(css[at:start].split()), css[start + 1:end - 1]
        if head.startswith(("@media", "@supports")):
            yield from rules(body, head)
        else:
            yield context, head, " ".join(body.split())
        at = end


def parts(selectors):
    found, depth, last = [], 0, 0
    for i, sign in enumerate(selectors):
        depth += {"(": 1, "[": 1, ")": -1, "]": -1}.get(sign, 0)
        if sign == "," and not depth:
            found.append(selectors[last:i].strip())
            last = i + 1
    return [*found, selectors[last:].strip()]


def wanted(selector):
    # an attribute value may hold a dot
    plain = re.sub(r"\[[^\]]*\]", "", selector)
    names = re.findall(r"[.#](-?[A-Za-z_][\w-]*)", plain)
    return all(name in NAMES for name in names) and "data-view=\"liste\"" not in selector and "data-breit" not in selector and "data-gross" not in selector


def pick(path, only=None):
    for context, selectors, body in rules(path.read_text(encoding="utf-8-sig")):
        if selectors.startswith("@font-face"):
            continue
        if selectors.startswith("@"):
            if only is None:
                yield context, selectors, body
            continue
        kept = [s for s in parts(selectors) if wanted(s) and (only is None or only in s)]
        if kept:
            yield context, ", ".join(kept), body


def write(found):
    out, open_context = [], ""
    for context, selectors, body in found:
        if context != open_context:
            out += ["}"] if open_context else []
            out += [f"{context} {{"] if context else []
            open_context = context
        out.append(f"{'    ' if context else ''}{selectors} {{ {body} }}")
    return out + (["}"] if open_context else [])


def main():
    nr = WEB / "wwwroot" / "nr"
    frames = lambda found: [r for r in found if not r[1].startswith("@") or r[1] in FRAMES]
    lines = ["/* Written by scripts/amt-grund.py out of the shared style sheets. Do not edit. */"]
    lines += write(pick(WEB / "wwwroot" / "app.css", only=".dokument-html"))
    lines += write(frames(pick(nr / "nullradix.css")))
    lines += write(frames(pick(nr / "weitere.css")))
    # the notice of a lost connection, on the one page that has a circuit
    modal = WEB / "Components" / "Layout" / "ReconnectModal.razor.css"
    lines += write(rules(modal.read_text(encoding="utf-8-sig")))
    TARGET.write_bytes(("\r\n".join(lines) + "\r\n").encode("utf-8"))


if __name__ == "__main__":
    main()
