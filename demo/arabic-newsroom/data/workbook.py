"""The demo's data workbook (demo-data.xlsx), read and written with the standard library only (no packages).

    python workbook.py to-json demo-data.xlsx model.json    every sheet as a list of rows (first row: column names)
    python workbook.py people  demo-data.xlsx people.json   the accounts and their grants, for AppHost.cs
    python workbook.py cast    demo-data.xlsx cast.json     the cast the demo console shows
"""
import json
import re
import sys
import zipfile
from xml.etree import ElementTree as ET
from xml.sax.saxutils import escape, quoteattr

NS = {"m": "http://schemas.openxmlformats.org/spreadsheetml/2006/main"}
RID = "{http://schemas.openxmlformats.org/officeDocument/2006/relationships}id"


def _column(ref):
    n = 0
    for c in re.match(r"[A-Z]+", ref).group(0):
        n = n * 26 + ord(c) - 64
    return n - 1


def _letters(i):
    s = ""
    i += 1
    while i:
        i, r = divmod(i - 1, 26)
        s = chr(65 + r) + s
    return s


def read(path):
    """{sheet name: [ {column: text} ]}; empty cells are left out, so are empty rows."""
    with zipfile.ZipFile(path) as z:
        shared = []
        if "xl/sharedStrings.xml" in z.namelist():
            for si in ET.fromstring(z.read("xl/sharedStrings.xml")).findall("m:si", NS):
                shared.append("".join(t.text or "" for t in si.iter("{%s}t" % NS["m"])))
        rels = {r.get("Id"): r.get("Target") for r in ET.fromstring(z.read("xl/_rels/workbook.xml.rels"))}
        sheets = {}
        for sheet in ET.fromstring(z.read("xl/workbook.xml")).find("m:sheets", NS):
            target = rels[sheet.get(RID)].lstrip("/")
            if not target.startswith("xl/"):
                target = "xl/" + target
            grid = []
            for row in ET.fromstring(z.read(target)).iter("{%s}row" % NS["m"]):
                cells = {}
                for c in row.findall("m:c", NS):
                    kind, v = c.get("t"), c.find("m:v", NS)
                    if kind == "inlineStr":
                        text = "".join(t.text or "" for t in c.iter("{%s}t" % NS["m"]))
                    elif v is None:
                        continue
                    elif kind == "s":
                        text = shared[int(v.text)]
                    elif kind == "b":
                        text = "yes" if v.text == "1" else "no"
                    else:
                        text = v.text
                        if re.fullmatch(r"-?\d+\.0", text):
                            text = text[:-2]
                    if text != "":
                        cells[_column(c.get("r"))] = text
                grid.append(cells)
            if not grid:
                sheets[sheet.get("name")] = []
                continue
            header = grid[0]
            sheets[sheet.get("name")] = [
                {header[i]: v for i, v in row.items() if i in header} for row in grid[1:] if row
            ]
        return sheets


def write(path, sheets):
    """sheets: [(name, [columns], [row dicts])]. A styled header row, frozen, with a filter; text wraps."""
    types, book, rels = [], [], []
    with zipfile.ZipFile(path, "w", zipfile.ZIP_DEFLATED) as z:
        for n, (name, columns, rows) in enumerate(sheets, 1):
            widths = []
            for col in columns:
                longest = max([len(col)] + [len(str(r.get(col, ""))) for r in rows])
                widths.append(min(max(longest + 2, 10), 60))
            xml = ['<?xml version="1.0" encoding="UTF-8" standalone="yes"?><worksheet xmlns="%s">' % NS["m"],
                   '<sheetViews><sheetView workbookViewId="0"><pane ySplit="1" topLeftCell="A2" state="frozen"/></sheetView></sheetViews>',
                   "<cols>" + "".join('<col min="%d" max="%d" width="%d" customWidth="1"/>' % (i, i, w) for i, w in enumerate(widths, 1)) + "</cols>",
                   "<sheetData>"]
            for r, row in enumerate([dict(zip(columns, columns))] + rows, 1):
                xml.append('<row r="%d">' % r)
                for i, col in enumerate(columns):
                    value = row.get(col)
                    if value is None or value == "":
                        continue
                    ref = "%s%d" % (_letters(i), r)
                    xml.append('<c r="%s" t="inlineStr" s="%d"><is><t xml:space="preserve">%s</t></is></c>'
                               % (ref, 1 if r == 1 else 2, escape(str(value))))
                xml.append("</row>")
            xml.append("</sheetData>")
            if columns:
                xml.append('<autoFilter ref="A1:%s%d"/>' % (_letters(len(columns) - 1), len(rows) + 1))
            xml.append("</worksheet>")
            z.writestr("xl/worksheets/sheet%d.xml" % n, "".join(xml))
            types.append('<Override PartName="/xl/worksheets/sheet%d.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>' % n)
            book.append('<sheet name=%s sheetId="%d" r:id="rId%d"/>' % (quoteattr(name), n, n))
            rels.append('<Relationship Id="rId%d" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet%d.xml"/>' % (n, n))
        z.writestr("[Content_Types].xml",
                   '<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">'
                   '<Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/>'
                   '<Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>'
                   '<Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/>'
                   + "".join(types) + "</Types>")
        z.writestr("_rels/.rels",
                   '<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">'
                   '<Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/></Relationships>')
        z.writestr("xl/workbook.xml",
                   '<?xml version="1.0" encoding="UTF-8" standalone="yes"?><workbook xmlns="%s" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets>%s</sheets></workbook>'
                   % (NS["m"], "".join(book)))
        rels.append('<Relationship Id="rIdStyles" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/>')
        z.writestr("xl/_rels/workbook.xml.rels",
                   '<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">%s</Relationships>' % "".join(rels))
        z.writestr("xl/styles.xml",
                   '<?xml version="1.0" encoding="UTF-8" standalone="yes"?><styleSheet xmlns="%s">'
                   '<fonts count="2"><font><sz val="11"/><name val="Calibri"/></font><font><b/><sz val="11"/><color rgb="FFFFFFFF"/><name val="Calibri"/></font></fonts>'
                   '<fills count="3"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill>'
                   '<fill><patternFill patternType="solid"><fgColor rgb="FF14557B"/></patternFill></fill></fills>'
                   '<borders count="1"><border/></borders><cellStyleXfs count="1"><xf/></cellStyleXfs>'
                   '<cellXfs count="3"><xf/><xf fontId="1" fillId="2" applyFont="1" applyFill="1"/>'
                   '<xf numFmtId="49" applyNumberFormat="1" applyAlignment="1"><alignment vertical="top" wrapText="1"/></xf></cellXfs></styleSheet>' % NS["m"])


def split(text):
    return [part.strip() for part in (text or "").split("|") if part.strip()]


def people(sheets):
    return [
        {"email": u["email"], "name": u["nameAr"], "tenant": u.get("tenant", "alfajr"), "role": u.get("tenantRole", "member"),
         "grants": split(u.get("grants"))}
        for u in sheets.get("Users", [])
    ]


def main(argv):
    command, source, target = argv
    sheets = read(source)
    cast_keys = ("key", "email", "nameAr", "nameEn", "roleAr", "roleEn", "doesAr")
    if command == "people":
        data = people(sheets)
    elif command == "cast":
        data = [{k: u.get(k, "") for k in cast_keys} for u in sheets["Users"] if u.get("tenant") == "alfajr"]
    else:
        data = sheets
    with open(target, "w", encoding="utf-8") as f:
        json.dump(data, f, ensure_ascii=False, indent=1)


if __name__ == "__main__":
    main(sys.argv[1:])
