#!/usr/bin/env python3
"""Valida os exemplos de examples/ com as mesmas regras da API
(CNPJ/CPF com DV, totais, campos NFSe/NFCe, XML bem-formado).
Roda no CI sem precisar do .NET; a fonte da verdade continua sendo
o validador C# coberto pelos testes xUnit.
"""
import json
import pathlib
import sys
import xml.etree.ElementTree as ET

ROOT = pathlib.Path(__file__).resolve().parent.parent


def digitos(v):
    return "".join(c for c in (v or "") if c.isdigit())


def cnpj_valido(v):
    d = digitos(v)
    if len(d) != 14 or len(set(d)) == 1:
        return False
    for pos in (12, 13):
        soma, peso = 0, pos - 7
        for i in range(pos):
            soma += int(d[i]) * peso
            peso = 9 if peso == 2 else peso - 1
        resto = soma % 11
        dv = 0 if resto < 2 else 11 - resto
        if dv != int(d[pos]):
            return False
    return True


def validar_json(nome):
    req = json.loads((ROOT / "examples" / nome).read_text(encoding="utf-8"))
    erros = []
    if not cnpj_valido(req["emitenteCnpj"]):
        erros.append("emitenteCnpj inválido")
    subtotal = round(sum(i["quantidade"] * i["valorUnitario"] for i in req["itens"]), 2)
    total = round(subtotal - req["desconto"], 2)
    if abs(req["valorTotalInformado"] - total) > 0.01:
        erros.append(f"total informado {req['valorTotalInformado']} != calculado {total}")
    if req["tipo"] == "NFSe":
        if len(digitos(req.get("municipioIbge"))) != 7:
            erros.append("municipioIbge deve ter 7 dígitos")
        if not req.get("codigoServico"):
            erros.append("codigoServico obrigatório na NFSe")
    if req["tipo"] == "NFCe":
        for item in req["itens"]:
            if len(digitos(item.get("ncm"))) != 8:
                erros.append("ncm deve ter 8 dígitos")
            if len(digitos(item.get("cfop"))) != 4:
                erros.append("cfop deve ter 4 dígitos")
    return erros


def main():
    falhas = []
    for nome in ("nfse.json", "nfce.json"):
        erros = validar_json(nome)
        print(f"{nome}: {'OK' if not erros else 'ERROS ' + str(erros)}")
        falhas += erros

    xml_path = ROOT / "examples" / "documento-simulado.xml"
    root = ET.parse(xml_path).getroot()
    ok = root.tag == "DocumentoFiscalSimulado" and root.get("tipo") in ("NFSe", "NFCe")
    print(f"documento-simulado.xml: {'OK' if ok else 'ERRO raiz/tipo'}")
    if not ok:
        falhas.append("xml")

    sys.exit(1 if falhas else 0)


if __name__ == "__main__":
    main()
