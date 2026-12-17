`# Los reportes que la DGII le pide al contribuyente: 607, 606, 608 y el resumen de consumo
`
`Feature: `reportes-dgii`
`Rama: `feature/reportes-dgii` (creada el 2026-12-07 desde `development` @ `191c936`)
`Delivery: ask-on-risk
`Test runner: `dotnet test Volterp.Tests/Volterp.Tests.csproj`
`
`Objetivo: que el sistema produzca lo que la DGII pide periódicamente (la 607 con el detalle de las ventas, el resumen de facturas de consumo, la 606 de compras, la 608 de comprobantes anulados) sin que el contador exporte a mano.
`
`Estado: **EN CURSO — todas las unidades del plan cerradas (RD2, RD2b, RD2c, RD2d, RD2e, RD3, RD4, RD4b, RD4c, RD4e, RD4f, RD4g, RD4h, RD4i, RD5, RD5b, RD6, RD7, RD8, RD9); RD1 y RD4d canceladas a propósito.** Merge a `development` decidido por el dueño el 2026-12-17 (L33 ✓). La feature arrancó el 2026-12-07 en la rama `feature/reportes-dgii` (log L5 ✓), con el alcance que fijó el dueño: solo los reportes, en el orden de RD0 ✓.
`
`## Specs
`
`### S1
`
`> "hay que tener en cuenta las B01 y B02 etc."
`
`### S2
`
`> "por eso el sistema es modular si quieres la facturacion electronica se te habilita sino sigues facturando normal"
`
`### S3
`
`> "osea el sistema ya de por si esta pensado para la FE, pero tambien si el cliente no desea FE puede facturar normal con el mismo sistema, es a eso que me refiero por eso nos NCF deben tambien usarse normal los b02, b01 etc"
`
`### S4
`
`*Derivada de S1 y verificada en la investigación*: **B01 y B02 no son formularios de la DGII: son los tipos de NCF**. B01 = Factura de Crédito Fiscal (E31 en electrónico) y B02 = Factura de Consumo (E32). El código ya lo dice: `Volterp.Domain/Enums/NormalFiscalDocumentType.cs:8-13` ("the credit fiscal invoice is 31 electronically and B01 on paper") y el `NormalFiscalSequence` es "el rango de NCF" (`NormalFiscalSequence.cs:5-8`).
`
`Consecuencia: lo que al dueño le preocupa **no es emitir el NCF** (eso ya existe: `NormalFiscalDocumentService.IssueAsync` + `NormalFiscalSequenceRepository`), **es reportar esos NCF a la DGII cada mes**.
`
`### S5
`
`*Derivada de S1, verificada contra los documentos oficiales*: los formularios que un contribuyente pequeño y mediano tiene que remitir:
`
`| Formulario | Qué es | Vence | Canal |
`|---|---|---|---|
`| **606** | Compras de bienes y servicios (costos, ITBIS al costo, retenciones) | mensual, día 15 | Oficina Virtual (TXT) |
`| **607** | Ventas de bienes y servicios: **el detalle de los B01** y de los **B02 ≥ RD$250,000** (con la identificación del comprador) | mensual, día 15 | Oficina Virtual (TXT) |
`| **607 / módulo "Resumen General de Facturas de Consumo"** | Los **B02 < RD$250,000** van agregados: cantidad de NCF, monto facturado, ITBIS facturado, ISC, otros impuestos, propina | mensual, día 15 | módulo de la OFV |
`| **608** | Comprobantes anulados (NCF anulados y la razón) | mensual, día 15 | Oficina Virtual (TXT) |
`| **609** | Pagos al exterior | mensual, día 15 | Oficina Virtual (TXT) |
`| **IT-1 + Anexo A** | ITBIS | mensual, día 20 | OFV (primero los formatos de envío, después el Anexo A, después el IT-1) |
`| **IR-17** | Retenciones de ISR a terceros | mensual, día 10 | OFV |
`| **IR-3 / IR-13** | ISR retenido a asalariados / resumen anual | mensual día 10 / anual 15-mar | OFV |
`| **IR-1 / IR-2** | ISR anual de persona física / jurídica | 90 / 120 días tras el cierre | OFV |
`
`El detalle de la 607 son 23 columnas; la 606 tiene su instructivo propio. Fuentes: *Guía informativa sobre los Formularios de Envío de Datos* (mayo 2026), *Paso a paso envío de datos* (marzo 2026), *Instructivo de llenado y envío del formato 607*, *Guía del Contribuyente No. 5 – Comprobantes Fiscales* (mayo 2022).
`
`### S6
`
`*Derivada de S5, verificada contra la documentación oficial*: **el e-CF reemplaza a la 607 de ventas, pero no a la 606 de compras**.
`
`- Guía para el Cumplimiento Tributario de Nuevos Contribuyentes (dic 2025): *"El Formato 607 se usa para enviar las ventas de bienes y servicios. Si emites facturas electrónicas no tienes la obligación de remitir este formato."*
`- El informe técnico del e-CF lo dice del lado de las compras: los documentos recibidos se reportan en la 606 (`docs/Informe-Tecnico-eCF-v1.0.txt:534-536`).
`- El resumen de las facturas de consumo electrónicas **menores de RD$250,000** va por otro camino: el **RFCE** (Recepción de Resumen Factura de Consumo e-CF), que es un XML por factura, no un agregado (`docs/DescTec-Servicios-DGII.txt:423-425, 520-533`).
`- Si el contribuyente no tuvo operaciones, los formatos se remiten **en cero** (606/607/608).
`
`Lo que **no** está documentado (y hay que confirmar con la DGII o con el contador): si el 608 sigue aplicando a los emisores electrónicos, y si el emisor electrónico sigue usando el módulo de "Resumen General de Facturas de Consumo".
`
`## Hallazgos con evidencia (lo que el sistema ya tiene y lo que no)
`
`### Lo que ya está
`
`| Dato | Dónde | Para qué sirve |
`|---|---|---|
`| Fecha del comprobante | `Sale.BusinessDate` (`Sale.cs:20`) | columna "Fecha Comprobante" de la 607 y el período |
`| Identificación del comprador | `Sale.ReceptorTaxId` (`Sale.cs:28`), `Client.TaxId` (`Client.cs:15`), tipo en `Rnc.Type` (`Rnc.cs:36,60-70`) | columnas 1-3 de la 607 (**no hay tipo "Pasaporte"**) |
`| Número del comprobante | `ElectronicInvoice.ENCF` (`ElectronicInvoice.cs:13`), `NormalFiscalDocument.Number` (`NormalFiscalDocument.cs:15`) | columna 3 de la 607 (e-NCF para el electrónico, NCF para el de papel) |
`| Comprobante modificado | `Sale.ModifiedENCF` (`Sale.cs:36`) | columna 4 de la 607 |
`| Monto y ITBIS | `Sale.Subtotal` / `Sale.Itbis` (`Sale.cs:46-47`) | columnas 8-9 de la 607 |
`| ITBIS por tasa | `SaleItem.TaxCode` / `Subtotal` (`Sale.cs:149-150`) + `EcfTaxRates` (18/16/0) | bases y ITBIS por tasa (RFCE y Anexo A) |
`| Código de seguridad | `ElectronicInvoice.SecurityCode` (`ElectronicInvoice.cs:27`) | `CodigoSeguridadeCF` del RFCE |
`| Tipo de comprobante | `Sale.DocumentType` | B01 o B02 |
`| Anulación | `ElectronicInvoice.Annull()` y `Status` | los candidatos de la 608 |
`
`### Lo que no está (y por eso los reportes no se pueden producir)
`
`| Falta | Detalle | Formulario que lo bloquea |
`|---|---|---|
`| **Ninguna entidad de período fiscal** | No hay un período que cierre el mes: solo `Volterp.Domain/Time/ReportingPeriod.cs:16`, que es un helper del dashboard | 606, 607, 608 |
`| **Ninguna fila de "reporte de ventas al detalle"** | Nada produce las filas de la 607 | 607 |
`| **Sin NCF ni RNC del proveedor en la compra** | `Supplier` no tiene `TaxId` (`Supplier.cs:8-20`) y `Purchase` no tiene NCF | 606 |
`| **Sin tasa de ITBIS en los ítems de compra** | `PurchaseItem` no tiene `TaxCode` (`PurchaseItem.cs:8-16`) | 606 |
`| **Sin forma de pago ni fecha de pago en la venta** | La 607 pide las formas de pago (efectivo, cheque, tarjeta, crédito, bonos, permuta) en 7 columnas; `Sale` no las tiene (`RfceIdentity.Payments` existe en el modelo del RFCE pero no tiene origen en el dominio) | 607, Anexo A |
`| **Sin "Tipo de Ingreso"** | La 607 pide una de 6 categorías de ingreso | 607 |
`| **Sin razón de anulación** | `NormalFiscalDocument` no tiene estado ni bandera de anulado; `Sale.Cancel()` solo funciona desde `Pending` (`Sale.cs:74-79`) | 608 |
`| **El RFCE no está conectado** | `RfceXmlWriter` solo se usa dentro de `Volterp.ElectronicInvoicing` y en el QR (`ElectronicInvoiceService.cs:940`): no hay mapeo de la venta al documento RFCE ni llamada al web service | RFCE (T29 del plan de e-CF) |
`
`## Propuesta: el período fiscal (RD1) — a la espera del OK
`
`El período fiscal es la base de las dos cosas: el archivo que se sube a la OFV sale de un período, y el RFCE se numera dentro de un período.
`
`**La entidad** (`FiscalPeriod`, tenant-scoped):
`
`| Campo | Para qué |
`|---|---|
`| `Id`, `CompanyId` | el período es de una empresa |
`| `Year`, `Month` | el mes (el período fiscaltitel es el mes) |
`| `Status` | `Open` / `Closed` |
`| `RfceSequence` | el consecutivo del **RFCE** del período: cada factura de consumo menor de RD$250,000 reporta una por una (la norma lo dice: “a través del Formulario de Resumen Factura de Consumo Electrónica”), y cada una lleva su número dentro del período |
`| `ClosedAt`, `ClosedBy` | quién lo cerró y cuándo |
`
`**Las reglas**:
`1. **Un período abierto por empresa.** El que se abre al empezar el mes nuevo.
`2. **Cerrado es cerrado**: las ventas de un período cerrado no se tocan (ni se editan ni se anulan) → los números que ya se reportaron a la DGII no pueden cambiar por debajo.
`3. **El RFCE se manda por venta** (no agregado): cada factura de consumo menor de RD$250,000 es un XML con su número de secuencia dentro del período.
`4. La **anulación** de un comprobante va a la **608 del período en que se anula**, no al de la venta → la 608 cuenta anulaciones, no ventas.
`
`**Lo que hay que decidir** (del dueño):
`- ¿El período lo **cierra el usuario** (con un botón que además genera los archivos) o se cierra solo al cambiar de mes? Mi recomendación: **lo cierra el usuario**, porque el cierre es el momento en que se genera lo que se manda.
`- ¿Puede un negocio tener **más de un período abierto** (por ejemplo, cuando se atrasa en reportar)? Mi recomendación: **no** — un solo período abierto, y el anterior se cierra al abrir el nuevo.
`
`## L4 — 2026-11-21 — la norma NO habla de "período fiscal": era invención nuestra
`
`> (el dueno: *"lo del periodo fiscal la doc no lo especifica?"*)
`
`Se fue a los documentos de la DGII que ya están en `docs/` a buscar qué dice la norma (no lo que opino el agente ✓). El resultado corrige el plan en tres puntos:
`
`**1. No existe el concepto de "período fiscal"** ✓ → en `docs/` no hay definición, ni plazo, ni cierre, ni consecutividad por período ✓ → **la entidad `FiscalPeriod` que había propuesto era una invención nuestra** ✓ → **no se construye** ✓.
`
`**2. El RFCE es un XML POR FACTURA, no un agregado del período** ✓:
`- *"Los contribuyentes que emitan facturas de consumo electrónicas menores a DOP$250 mil ... deberán enviar ... las ventas realizadas mediante este tipo de e-CF, en el formato XML que se establece en este documento"* (`docs/Formato-Resumen-Factura-Consumo-Electronica-v1.0.txt:13-15` ✓).
`- El resumen lleva **el e-NCF de esa factura** (`:69-70` ✓) y la consulta a la DGII es por RNC + e-NCF + código de seguridad (`docs/DescTec-Servicios-DGII.txt:675-678` ✓) → **no hay contador por período** ✓ → el campo `RfceSequence` que había propuesto **no tiene respaldo** ✓ → no va.
`- El `MontoPeriodo` es un **monto** derivado de la propia factura (`= Monto Total + Monto No Facturable` ✓), no un rango de fechas ✓.
`
`**3. Las 72 horas y los quince días son de la CONTINGENCIA**, no de un período ✓ (`docs/Informe-Tecnico-eCF-v1.0.txt:1524-1525` ✓ y `:1556-1557` ✓).
`
`**Y lo que la norma sí resuelve (lo que yo quería inventar con el período congelado)** ✓: *"Las correcciones de un e-CF serán realizadas únicamente mediante el uso de notas de crédito o débito electrónicas"* (`docs/Informe-Tecnico-eCF-v1.0.txt:575-576` ✓) y la anulación por el web service **solo si el documento todavía no se envió** (`:583-586` ✓) → la trazabilidad la da la norma, no un estado nuestro ✓.
`
`**Lo que queda de RD1**: nada como entidad de período ✓ → el trabajo real es **el RFCE por factura** (que ya es la T29 del plan de e-CF ✓) y, más adelante, **los 606/607/608 generados para un mes** (un filtro sobre las ventas de ese mes, no un período congelado ✓).
`
`**Lo que hay que confirmar con la DGII** (no está en `docs/` ✓): la cadencia y el plazo de los 606/607/608 (la tabla de "mensual, día 15" de la S5 viene de guías externas, no de los documentos del repo ✓) → lo consulta tu esposa, que es de la accounting ✓.
`
`## Propuesta: el RFCE por factura (RD1bis) — a la espera del OK
`
`La norma es clara acá (ver el log L4 ✓): **cada factura de consumo electrónica menor de RD$250,000 manda su propio XML de resumen**, identificado por el e-NCF de esa factura, y se consulta a la DGII por RNC + e-NCF + código de seguridad ✓.
`
`**Lo que hay que construir**:
`1. El mapeo de la venta al XML del RFCE (el `RfceXmlWriter` ya existe en la library ✓ → falta el **mapeo desde la venta** ✓ y la **llamada al web service** de recepción ✓, que es la T29 del plan de e-CF ✓).
`2. El **código de seguridad** del e-CF viaja en el resumen ✓ (`ElectronicInvoice.SecurityCode` ✓ ya existe ✓).
`3. La cola: el resumen se manda **después** de que el e-CF esté firmado ✓ → si el e-CF falla, no hay resumen ✓ → y si el resumen es rechazado, se corrige y se reenvía ✓ (la norma lo dice ✓).
`4. El **monto del período** se calcula de la propia factura ✓ (`Monto Total + Monto No Facturable` ✓) → no hay que acumular nada ✓.
`
`**Lo que NO hace falta** (y por eso el trabajo es mucho más chico de lo que parecía): la entidad de período ✓, el contador por período ✓, el congelamiento de ventas ✓ (la norma ya resuelve las correcciones con notas de crédito/débito ✓).
`
`**Lo que hay que confirmar con la DGII** (no está en los documentos del repo ✓): la cadencia y el plazo de los 606/607/608 ✓ → lo consulta tu esposa ✓.
## Tasks

| ID | S# linked | Route | Status | Commit |
|---|---|---|---|---|
| RD2 | S5 | inline (parent) | done (2026-12-07) — `44f746a` | La **fila de la 607**: el lector de las ventas del período con NCF, comprador, fecha, montos e ITBIS, en el orden y con el formato de las 23 columnas del instructivo |
| RD3 | S5, S2 | inline (parent) | done (2026-12-07) — el commit que lo carga está en el log (L11) | El **TXT de la 607** y el **agregado del resumen de consumo** (los B02 menores a RD$250,000): el archivo que se sube a la OFV |
| RD4 | S5 | inline (parent) | done (2026-12-10) — `3ee04d3` | La **606 de compras**: el lector + `Sales606TextWriter` + `GET api/dgii-reports/sales-606.txt`. Hoy el **100% de la compra es bien** (casilla 9) y la casilla 8 va en cero (decisión del dueño, L14); la clasificación vive en la línea de la compra para que el primer servicio sea **dato, no código**. El lector también trae las **compras recibidas como e-CF** (`docs/Informe-Tecnico-eCF-v1.0.txt:534`: el receptor de un e-CF reporta la compra en la 606) |
| RD4b | S5 | inline (parent) | done (2026-12-10) — `b751e29` | El **dominio de la compra** para la 606: el RNC del proveedor (`Supplier.TaxId` + la foto en la compra), el NCF, la forma y la fecha de pago, el **tipo de bienes y servicios comprados** (casilla 3, los 11 valores del instructivo), y en la línea la **tasa de ITBIS copiada del producto** y la clasificación **bien/servicio** (default **Bien**, L14). Defaults **en el modelo** (`HasDefaultValue` + `ValueGeneratedNever`), como en RD2b. Las casillas de retenciones (12-15, 17-18, 20-22) **no se modelan**: el ERP no las tiene y las entra el contador en la OFV, igual que los ceros de la 607 (L13). Hecho: la fecha del documento es el `BusinessDate` que ya tenía (sin columna nueva) y el tipo de identificación se deriva en la lectura |
| RD5 | S5 | inline (parent) | done (2026-12-07) — `7c434cf` | La **608 de anulados**: la razón y la fecha de la anulación, en el comprobante normal (que hoy no tiene estado) y en el electrónico |
| RD6 | S5 | inline (parent) | done (2026-12-10) — `b41b3bc` | El **RFCE**: **el trabajo ya está escrito** en el wip `wip/rfce-y-bugs-2026-11-21` (`595567a`: el mapper, el cliente DGII, el writer XML y sus tests) → la unidad es **traer ese commit a esta rama** y revisarlo/adaptarlo, no reimplementarlo (L20) |
| RD7 | S2, S3 | handoff al front (`erp-mvp`) | done (2026-12-10) — `3ee2ed4` | La **pantalla del período**: qué se generó, qué falta y qué se subió. **Vive dentro del módulo de contabilidad** del front, junto con los datos contables de RD2c (decisión del dueño: "el 607, 606 todo eso vive en contabilidad"), y es el módulo que hoy no existe. Hecho: muestra los tres formatos con su archivo para subir y las filas de la 607, y se abre desde la fila de sub-navegación del módulo. **Lo que le falta**: las filas del 608 y del 606 y el "qué falta" → es la fila RD4g del back |
| RD2b | S5 | inline (parent) | done (2026-12-07) — `a178731` | La **forma de pago** y el **tipo de ingreso** en la venta: las siete casillas de pago (17-23) del instructivo de la 607 y su casilla 5. Sin ellas la suma de las casillas de pago no puede igualar el total de la factura, y el archivo lo rechaza la OFV. Columnas nuevas en `Sale`, enums del dominio y migración |
| RD2c | S5 | handoff al front (`erp-mvp`) | done (2026-12-10) — `881c9f8` (front) | La **pantalla del módulo de contabilidad** que muestra los datos contables de las ventas y de las compras: los cuatro hechos de una venta (forma de pago, tipo de ingreso, tipo de anulación y su fecha) y los de una compra (NCF, fecha de pago, forma de pago, tipo de compra, y el bien/servicio de cada línea). **El front expone en cada módulo lo de cada módulo**: el cajero y el vendedor no ven nada de eso, y los DTO del back **sí pueden llevarlos** (decisión del dueño). **Sale sobre `development`** (L20) y **agrega** una pantalla al módulo de contabilidad: no toca lo que ya hay |
| RD2d | S5 | inline (parent) | done (2026-12-07) — `754a7e3` | La fila de la 607 con los datos de la venta: el **código del tipo de ingreso** en su casilla y el **total con impuestos** en la casilla de la forma de pago, con las otras seis vacías |
| RD2e | S5 | inline (parent) | done (2026-12-07) | El detalle de la 607 son las ventas **en papel** (el e-CF reemplaza a la 607) y las facturas de consumo menores de RD$250,000 no van al detalle: van al módulo "Resumen General de Facturas de Consumo" (el conteo de NCF y el monto facturado, en cero si no hay) |
| RD5b | S5 | inline (parent) | done (2026-12-07) — `074e087` | El **tipo de anulación** (los diez valores de la casilla 3 de la 608) y la **fecha de anulación de negocio**: hoy `Sale.VoidReason` es texto libre y `Sale.VoidedAt` es un instante UTC, y la 608 pide el tipo y la fecha de emisión del comprobante |
| RD9 | S5 | inline (parent) | done (2026-12-10) — `962140e` | El back **expone los cuatro hechos contables de la venta** en su `SaleDto` (forma de pago, tipo de ingreso, tipo de anulación y su fecha): la pantalla de contabilidad los necesita y el back **puede llevarlos en el DTO** (decisión del dueño). Aditivo: no cambia el comportamiento de nada, solo lo que se publica |
| RD4g | S5 | inline (parent) | done (2026-12-10) — `238a1da` | La **API que necesita la pantalla del período** del front: las filas del 608 y del 606 (hoy solo hay un endpoint de filas, el de la 607) y el **resumen del período** (el contribuyente, el período, y por cada formato: cuántos registros tiene el archivo, cómo se llama y **qué falta** —las compras y los documentos electrónicos que quedaron fuera del archivo y por qué). Sin esto la pantalla del período muestra los tres archivos y las filas de la 607, y no el resto. Hecho: `GET api/dgii-reports/sales-608`, `GET api/dgii-reports/sales-606` y `GET api/dgii-reports/summary`; los motivos viajan como **códigos** (el front los traduce) y los conteos del resumen se reusan de los del archivo, no se recalculan |
| RD4h | S5 | worker | done (2026-12-10) — `2011a2c` | Los tres hallazgos del **verificador independiente** de la 606 (que dio *ship*): (1) la **forma de pago** de un e-CF recibido sin compra en la ERP salía vacía y la casilla 23 no admite blanco → ahora sale del **documento firmado** (`TipoPago`: Contado → `01` Efectivo, Crédito → `04` Compra a crédito; la compra de la ERP sigue mandando cuando existe, y un documento sin forma de pago determinable **queda fuera del archivo** con su motivo, porque una línea inválida rechaza el formulario entero); (2) el **NCF modificado** de una nota de crédito o débito recibida (tipos 33 y 34) no se reportaba → ahora sale del documento firmado (`InformacionReferencia/NCFModificado`, que el lector del e-CF ya exponía); (3) tres **tests de regresión** que nada fijaba: el encabezado con guiones, el orden de las 23 casillas (la fixture vieja las dejaba todas en `0.00`, así que intercambiar dos pasaba) y el nombre de la descarga |
| RD8 | S5 | inline (parent) | done (2026-12-10) — `dda8f37` | **El encabezado del TXT (607 y 608)**: el instructivo pide un "Encabezado del Formato" (RNC o Cédula, período AAAAMM y cantidad de registros) y el archivo que genera el código **no lo escribe** → confirmar contra la macro oficial y la herramienta de pre-validación de la DGII (L15). Hecho: el encabezado se arma en el writer (`RNC\|AAAAMM\|CANTIDAD`), la cantidad es el número de líneas de detalle y los tests lo fijan (mes vacío, cantidad > 2 y sin BOM). **Lo que queda**: la forma de la línea la confirma la macro de la DGII (riesgo 3) y los máximos (65.000 / 4.999) no los impone el código |
| RD4c | S5 | inline (parent) | done (2026-12-10) — `f97351d` | La **API de compras** acepta y devuelve los datos fiscales de RD4b (los DTOs de compra, de línea y de proveedor, y el servicio): sin esto la 606 no tiene de dónde leer. Hecho: los requests llevan el NCF, el NCF modificado, la fecha de pago, la forma de pago y el tipo de compra; la línea lleva el bien/servicio y **no** la tasa; el proveedor lleva su `TaxId` con el VO `Rnc`. Dos reglas fijadas con tests: el update **conserva** lo que no trae y la **foto** del proveedor se congela en la compra completada (L21) |
| RD4d | S5 | handoff al front (`erp-mvp`) | CANCELADO (2026-12-10) | El **formulario de compras del front** pedía el NCF, la fecha de pago, la forma de pago y el tipo de compra. **El dueño**: "esos datos son de contabilidad... el front básicamente debe exponer en cada módulo lo de cada módulo" → el formulario de compras **no** los pide: los llena la pantalla del módulo de contabilidad (RD2c). El back ya los acepta en el request, y como "no trae → conserva", el formulario no los borra |
| RD4e | S5 | inline (parent) | done (2026-12-10) — `e417bb0` | Las **compras recibidas como e-CF** en la 606: el instructivo dice que "deben remitirse en el 606 los Comprobantes Electrónicos adquiridos de los facturadores autorizados". El lector las trae **en solo lectura**, sin tocar el módulo del e-CF (L20). Hecho: los montos y el ITBIS salen del **documento firmado** (leído con el lector del módulo de e-CF, que verifica la firma y **falla cerrado**), las filas se arman por **número de documento** (una compra del ERP y un e-CF con el mismo NCF son **una sola línea**) y la fecha del documento firmado decide el período |
| RD4f | S5 | inline (parent) | done (2026-12-10) — `831718f` | Las dos correcciones que dejó la verificación de RD4e: (a) un e-CF **comercialmente rechazado** no se reporta (un documento que no está en pie no se radica, igual que una compra sin NCF) y (b) cuando el e-CF declara **`IndicadorMontoGravado=1`** (los montos ya incluyen el ITBIS) las casillas 8 y 9 llevan el **monto sin impuestos** (la base) y el ITBIS se calcula sobre esa base |
| RD4i | S5 | worker | done (2026-12-10) — `5fcff0d` (el conversor UTC y los lectores) y `b599834` (los bordes del período y los seguimientos del verificador) | **Toda fecha del modelo llega a la base como UTC**: el conversor de valor de `OnModelCreating` re-etiqueta como UTC toda propiedad `DateTime`/`DateTime?` del modelo (la última línea de defensa contra el `Cannot write DateTime with Kind=Unspecified to PostgreSQL type 'timestamp with time zone'` que el dueño vio en producción), los lectores de los reportes filtran los instantes en UTC de forma explícita (el defecto que reventó la pantalla del período), y las fechas que llegan de un pedido sin zona se re-etiquetan en el borde donde faltaban: el vencimiento de los rangos autorizados (el electrónico y el normal), la ventana de contingencia de la empresa y las fechas del proveedor. **Cerrados los cuatro seguimientos del verificador (L31)**: las dos rutas de creación que faltaban (el empleado y la transacción contable), los bordes del período (un día dentro, un día fuera), la aserción del reloj (que dependía de la máquina) y los conteos y los tipos de columna del modelo |
`## Riesgos
`
`- **item 1 (datos)**: la 607 y la 606 se remiten con los números que el contribuyente ya usó; un archivo mal formado es un problema con la DGII, no un bug de la pantalla → los archivos se generan contra datos **congelados** del período cerrado.
`- **item 3 (contrato)**: el formato del TXT es el que la OFV acepta: un cambio en una columna rompe el envío → el formato se versiona con el instructivo oficial.
`- **item 6 (sin test)**: el formato se prueba con las columnas del instructivo, no con un caso real de la OFV → el test fija las columnas y los valores del instructivo, y el primer envío real lo valida la DGII.
`
`
`## Tareas cerradas
`
`Filas que salen de la tabla de tareas: el trabajo ya está hecho. El commit de cada una está en el Log.
`
`| ID | Detalle |
`|---|---|
`| RD0 | S1, S4, S5 · decisión del dueño · DONE · **La 607 de ventas entra primero**: el detalle de los B01 ✓ + el de los B02 ≥ RD$250,000 ✓ + el resumen agregado de las de consumo menores ✓ → después la **608** de anulados ✓ → después la **606** de compras ✓ (la grande: el proveedor no tiene RNC ✓) → el **RFCE** se conecta con T29 del plan de e-CF ✓. Decisión del dueño del 2026-11-21 (log L3) |
`| RD1 | S4, S5 · inline (parent) · CANCELADO · El **período fiscal** como entidad (mes que se cierra, estado, consecutivo por período): **la norma no lo define** ✓ → era una invención nuestra ✓ → **no se construye** ✓ (ver el log L4 ✓). Lo que hace falta es el **RFCE por factura** (que ya es la T29 del plan de e-CF ✓) |
`
`## Log
`
`### L1 — 2026-11-21
`
`> "otra cosa champ conversando con mi esposa que es contable ella me dijo que hay que tener en cuenta las B01 y B02 etc."
`
`### L2 — 2026-11-21 — el dueño aclara el modelo del producto
`
`> "porque no todos los negocios colmadones, mini markets y micro o medianos que quieran el sistema van a facturar electronicamente"
`
`> "por eso el sistema es modular si quieres la facturacion electronica se te habilita sino sigues facturando normal"
`
`> "osea el sistema ya de por si esta pensado para la FE, pero tambien si el cliente no desea FE puede facturar normal con el mismo sistema, es a eso que me refiero por eso nos NCF deben tambien usarse normal los b02, b01 etc"
`
`**Lo que se decidió**: el sistema **nace pensado para la FE** (una empresa nueva nace en modo `Electronic` ✓ → el default no se toca ✓) y **el que no quiere FE factura normal con el mismo sistema** ✓ → el camino del NCF (B01, B02) es de primera clase ✓ → **el modo no es un defecto**: el readiness de UX6 dejó de tratar "estoy en modo normal" como un blocker ✓ y pasó a seguir **el camino que la venta toma hoy** ✓ (`CompanyEmissionPolicy.UsesElectronicEmission` ✓ → en contingencia también se factura en papel ✓).
`
`**Lo que se descubrió**: B01 y B02 **no son formularios**, son los tipos de NCF ✓ → lo que al dueño le preocupa es el **reporte** de esos NCF ✓ → esta feature ✓.
`
`**Lo que falta decidir** (RD0): qué formularios entra al sistema primero ✓.
`
`### L3 — 2026-11-21 — RD0: los reportes que entran primero
`
`> (el dueño: *"la recomendacion en el 1"*)
`
`**Decisión**: la **607 de ventas** entra primero ✓ → el detalle de los **B01** ✓ + el detalle de los **B02 ≥ RD$250,000** ✓ + el **resumen agregado** de las facturas de consumo menores ✓ → después la **608** de los comprobantes anulados ✓ → después la **606** de las compras ✓ (que es la grande ✓ porque hoy el proveedor no tiene RNC ✓ ni los ítems de compra tienen tasa de ITBIS ✓) → y el **RFCE** se conecta con la T29 del plan de e-CF ✓.
`
`**Lo que esta feature tiene que dejar listo**: el **período fiscal** (RD1 ✓) es la base de las dos cosas ✓ → sin el, el archivo que se sube a la OFV no tiene de dónde salir ✓.
`
`### L4 — 2026-11-25 — reconciliación: la tabla de tareas queda solo con lo que falta
`
`**RD0 y RD1 salen de la tabla** (RD0 era la decisión del orden: 607 → 608 → 606 → RFCE; RD1 quedó cancelada: la norma no define el período fiscal). **La tabla queda con RD2-RD7, ninguna implementada.** RD2/RD3 dependen del instructivo de la DGII (las 23 columnas y el formato TXT de la OFV) y de la cadencia que confirma la contadora · RD4 necesita `Supplier.TaxId` y `PurchaseItem.TaxCode` (no existen) · RD5 necesita el estado de anulado en `NormalFiscalDocument` · RD6 es el mismo trabajo que T29c del plan e-CF · RD7 es la pantalla del período, en el front.
`
`### L5 — 2026-12-07 — la feature arranca: rama propia y alcance cerrado
`
`**Decisión del dueño** (textual): *"pues creamos ese feat y creemos los reportes eso de mierda mano"* · el alcance elegido es **solo los reportes DGII**, en el orden que RD0 ya había fijado: **607 → 608 → 606 → RFCE** ✓.
`
`**La rama**: `feature/reportes-dgii`, creada desde `development` @ `191c936` ✓ (`development` es la referencia y no se toca ✓).
`
`**Lo que aportó la reconciliación del 2026-12-07** (contra el código, no contra los planes):
`- RD1 sigue **CANCELADA** ✓ y ahora con más razón: el módulo de contabilidad entregó `AccountingPeriod` (estado `Open/Closed`, `ClosedAt`, `ClosedBy`, `ClosedEntryId` ✓) → la generación contra un período cerrado tiene dónde apoyarse sin inventar una entidad fiscal ✓.
`- El front ya tiene su pantalla de reportes contables (`src/pages/Reportes` ✓) y la config de los endpoints contables (`ACCOUNTING_REPORTS`, `ACCOUNTING_PERIODS` ✓), pero **no** hay ningún endpoint de la OFV → RD7 sigue siendo el handoff nuevo ✓.
`- El plan del front anota el hueco de fondo de la 606: *"`PurchaseDto` no tiene `subtotal` ni `itbis` → hoy no se puede calcular el 606"* ✓ → **RD4 arranca por el modelo de compra, no por el generador** ✓.
`- La otra mitad (el back) de los 7 endpoints de invitación **no es parte de esta feature**: en `development` no hay ninguna ruta de esos endpoints (verificado sobre todos los `.cs` el 2026-12-07 ✓) y el plan del front la tiene como `T8 PENDING` ✓ → vive en el carril de mercado ✓.
`
`**Los riesgos que este plan declara** (y que la entrega tiene que verificar): item 1 (datos — los archivos se generan contra datos **congelados** del período cerrado ✓), item 3 (contrato — el formato del TXT es el que la OFV acepta ✓) e item 6 (sin test — el formato se prueba con las columnas del instructivo, no con un caso real de la OFV ✓).
`
`### L6 — 2026-12-07 — el instructivo oficial de la DGII: los tres formatos, campo por campo
`
`**Lo que faltaba y se encontró**: los tres instructivos oficiales de la DGII — la 607 y la 606 ("Llenado y Remisión") y la 608 ("Instructivo de llenado y envío") — con su URL y su fecha de publicación (diciembre 2025 y marzo 2026). Con ellos salen las 23 casillas de la 607, las 23 del 606 y las 3 de la 608, con sus listas de valores permitidos y sus reglas. El detalle vive en la memoria `dgii/formatos-envio-607-606` ✓.
`
`**Lo que el instructivo cambia en el plan**:
`- **RD2b (fila nueva)**: la 607 exige la **forma de pago** (las siete casillas 17-23) y el **tipo de ingreso** (casilla 5), y la suma de las casillas de pago **tiene que ser igual al total de la factura** → sin ellas en el dominio el archivo es inválido → la venta necesita las dos columnas ✓.
`- **RD5b (fila nueva)**: la 608 pide el **tipo de anulación** (diez valores: deterioro de preimpresa, error de impresión, impresión defectuosa, corrección de la información, cambio de productos, devolución, omisión de productos, error de secuencia de NCF, cese de operaciones, pérdida o hurto de talonarios) y su **casilla 2 es la fecha en que se emitió el comprobante**, no la de la anulación → el void tiene que guardar el tipo y una fecha de negocio ✓.
`- La 607 **no tiene columna de tipo de comprobante**: lo dice el NCF (B01/B02 en el papel, 31/32 en el electrónico) → la fila no lo lleva ✓.
`- El tipo de identificación 3 es "pasaporte o ID tributaria" (en la versión anterior a mayo 2018 era "sin identificación, solo consumidores finales") → el dominio no tiene pasaporte: cae en el 3 y se anota como hueco ✓.
`- El **TXT** de la 607 se llama `DGII_F_607_<RNC>_<AAAAMM>.TXT` (el 606 y el 608, igual) → el generador debe producir ese nombre ✓.
`- La 606 admite **10.000** registros, la 607 **65.000** y la 608 **4.999** ✓.
`
`### L7 — 2026-12-07 — RD2: la fila de la 607
`
`**Qué se construyó**: el lector de las ventas del mes y la fila de los 23 campos del instructivo, en su orden.
`- `Volterp.Application/DTOs/DgiiReportDtos/Sales607RowDto.cs` — la fila: los 23 campos del instructivo en su orden (los que el dominio todavía no tiene, vacíos).
`- `Volterp.Application/DTOs/DgiiReportDtos/Sales607SourceDto.cs` — los hechos fiscales que lee la consulta.
`- `Volterp.Application/Interfaces/IDgiiReportRepository.cs` e `IDgiiReportService.cs`.
`- `Volterp.Application/Services/DgiiReportService.cs` — el pipeline `Either`: el período (año y mes) se valida, se pide el mes al repositorio y cada hecho fiscal se convierte en fila.
`- `Volterp.Infrastructure/Repositories/DgiiReportRepository.cs` — read model (no extiende `RepositoryBase`): los e-CF que salieron de `Draft` y los comprobantes normales de papel, unidos y ordenados por fecha y número.
`- `Volterp.Api/Controllers/DgiiReportsController.cs` — `GET api/dgii-reports/sales-607?year=&month=`.
`- El cableado: `IUnitOfWork`, `UnitOfWork`, `IServiceManager`, `ServiceManager` y el mapa de rutas (`["DgiiReports:GET"] = Permission.ReportsRead`) ✓.
`
`**Las decisiones que quedaron escritas en el código**:
`- A la 607 entran las ventas **completadas** con comprobante fiscal: las pendientes y las canceladas no tienen comprobante, las comerciales no llevan NCF, y las anuladas van a la 608 del mes en que se anulan ✓.
`- El e-CF en `Draft` no se emitió; el `Rejected` nunca fue una venta que reportar; el `Annulled` es de la 608 ✓.
`- El tipo de identificación sale del validador del dominio: `1` RNC de persona jurídica, `2` cédula, `3` pasaporte u otra identificación, o ninguna ✓.
`- El período es un filtro sobre `Sale.BusinessDate` (la fecha de negocio), no un rango congelado ✓.
`
`**Los huecos que quedan (y por eso la fila todavía no sirve para subir el TXT)**: los 13 campos que el dominio no tiene —tipo de ingreso, fecha de retención, retenciones, ITBIS percibido, ISC, otros impuestos, propina y las siete formas de pago— quedan vacíos, y hay un test que lo fija ✓ → van en **RD2b** (las columnas y la migración) y **RD2c** (el front) ✓.
`
`**Verificación**: RED observado (el proyecto de tests no compilaba: `CS0234`/`CS0246` sobre `DgiiReportDtos`, `Sales607SourceDto` e `IDgiiReportRepository`) → **13 tests verdes** (9 del servicio, 4 del controller) → suite completa del back como diferencial (el diff toca el wiring compartido: `IUnitOfWork`, `ServiceManager`, `IServiceManager` y el mapa de rutas) ✓.
`
`**Lo que sigue igual**: el período del reporte es un filtro sobre `Sale.BusinessDate` (la fecha de negocio), no un rango congelado ✓ · la 607 sale de las ventas **completadas** con comprobante fiscal (las anuladas van a la 608 del mes en que se anulan, según la Norma General 07-2018) ✓ · el remitente es el RNC de la empresa (`Company.TaxId`) ✓.
`
`### L8 — 2026-12-07 — RD2b: la venta lleva la forma de pago y el tipo de ingreso
`
`**Qué se construyó**: los dos hechos que el instructivo de la 607 exige y que el dominio no tenía.
`- `Volterp.Domain/Enums/PaymentMethod.cs` — las siete formas de pago de la 607, con **el número de casilla como valor** (17 a 23), como lo hacen `EcfDocumentType` y `NormalFiscalDocumentType` con el código oficial de la DGII ✓.
`- `Volterp.Domain/Enums/IncomeType.cs` — los seis tipos de ingreso (1 a 6) ✓.
`- `Sale` — `PaymentMethod` (efectivo por defecto) e `IncomeType` (ingresos por operaciones por defecto) ✓.
`- `SaleConfiguration` — las dos columnas con el default **en el modelo**, que es lo que la migración siembra ✓.
`- `CreateSaleRequest` y `UpdateSaleRequest` — los dos campos opcionales: un request que no los trae deja los defaults de la venta ✓.
`- La migración `AddSalePaymentMethodAndIncomeType` — dos columnas `integer` NOT NULL: `PaymentMethod` con default 17 e `IncomeType` con default 1 ✓.
`
`**El error que la unidad casi deja commiteado**: la primera migración que generó el EF puso `defaultValue: 0` en las dos columnas → **las ventas que ya estaban en la base quedaban con un valor que no pertenece a ninguna forma de pago ni a ningún tipo de ingreso** → la 607 de esas ventas reportaría una casilla que el instructivo no tiene. La causa: **el EF lee el default del modelo, no el del CLR** (`= PaymentMethod.Cash` en C# no lo ve). El arreglo: declararlo en la configuración (`HasDefaultValue(...)`) **con `ValueGeneratedNever()`**: sin eso el EF trata la columna como generada por el store y **omite el centinela 0** del INSERT → una venta con ese valor se guardaría con el default (17 o 1) en vez del que se eligió; con `ValueGeneratedNever()` la columna viaja siempre con el valor que el request trae ✓.
`
`**Lo que encontró el verificador independiente** (riesgo 1, datos ✓): los siete puntos, **OK** — la migración siembra 17 y 1 y su `Down` quita las dos columnas ✓ · los defaults están en el modelo ✓ · `ValueGeneratedNever` está en las dos ✓ · los enums usan solo casillas válidas (17-23 y 1-6, ningún miembro con 0) ✓ · el request lleva los dos valores en create y en update ✓ · el snapshot coincide con el modelo ✓ · sin otro riesgo para los datos de las ventas que ya están ✓. Dos asesorías aplicadas: **la API ata los enums por nombre pero acepta cualquier número** (mismo patrón de la casa con `SaleStatus` o `TaxCode`), así que ahora el servicio **rechaza un valor que no es una casilla** (`Enum.IsDefined`) ✓ · y el `SaleDto` todavía no expone los dos campos → es parte de **RD2c** (el handoff al front) ✓.
`
`**Lo que NO se pudo verificar sin una base de verdad** (queda pendiente del Postgres del dueño): la aplicación real de la migración y su rollback (`dotnet ef database update`), y el SQL sin base (`dotnet ef migrations script`). El verificador inspeccionó el SQL generado pero **nunca lo ejecutó** ✓.
`
`**Los tests que lo fijan**: `SalePaymentDefaultsTests` (los defaults del modelo, que el store no los genera, y que las casillas son las del instructivo), `SalePaymentFactsTests` (los defaults de la venta, los dos requests, el update parcial y los valores que no son casilla) y `MigrationChainTests` (el modelo contra el snapshot, y que la migración siembre las ventas que ya están con una casilla que existe) → una columna con el default mal puesto se ve en la suite sola ✓.
`
`**Verificación**: RED observado (el proyecto de tests no compilaba: `CS0103`/`CS1061`/`CS1739` sobre `PaymentMethod` e `IncomeType`) → **1418 verdes / 0 rojos / 8 saltados** (1426; los 8 necesitan un Postgres real) → **la migración NO se aplicó contra un Postgres real** (en esta máquina no hay ninguna instancia corriendo): el `has-pending-model-changes` y la cadena de migraciones quedan pendientes del Postgres del dueño ✓.

### L9 — 2026-12-07 — RD2d: la fila con los datos de la venta

**Qué se construyó**: la fila de la 607 deja de tener trece casillas vacías.
- `Sales607SourceDto` — los hechos fiscales que lee la consulta, ahora con la **forma de pago**, el **tipo de ingreso** y el **total** del comprobante ✓.
- `DgiiReportRepository` — las dos consultas (electrónica y de papel) traen los tres datos ✓.
- `DgiiReportService` — la fila: la **casilla 5** lleva el **código** del tipo de ingreso (el valor del enum *es* la casilla, así que no hay tabla de traducción que mantener) y las **siete casillas de pago** llevan el total en la casilla de la forma en que se pagó la venta, con las otras seis vacías ✓.

**La regla que quedó escrita**: los montos de las casillas de pago **incluyen los impuestos**, así que el total que va en la casilla es el del comprobante (subtotal + ITBIS) → **la suma de las casillas de pago da el total de la factura**, que es lo que el instructivo exige ✓.

**Lo que sigue igual**: la fila sigue hablando solo de lo que el dominio tiene (los campos que no existen van vacíos) y el TXT es el que los pone en cero ✓.

**Lo que falta corregir** (fila **RD2e**): el detalle de la 607 son las ventas **en papel** — el e-CF reemplaza a la 607, así que un contribuyente electrónico no la remite (S6 ✓) — y las facturas de consumo menores de RD$250,000 no van al detalle sino al módulo "Resumen General de Facturas de Consumo" (RD0 ✓). El lector de RD2 todavía mete las dos cosas ✓ → es lo que corrige RD2e, antes del TXT ✓.

### L10 — 2026-12-07 — RD2e: el detalle es el papel y el resumen de consumo

**Qué se construyó**:
- `DgiiReportRepository` — la consulta de los electrónicos **se va**: el e-CF reemplazó a la 607, así que la DGII ya tiene esas ventas ✓. La consulta de papel queda y suma el **tipo del documento** ✓.
- `DgiiReportService` — una sola consulta y el reparto: el detalle son las ventas que no van al resumen, y el resumen cuenta las de consumo por debajo del umbral y suma su monto ✓.
- `Sales607MonthDto` (las filas + el resumen) y `Sales607ConsumptionSummaryDto` (conteo + monto) ✓.
- `DgiiReportsController` — la ruta devuelve el mes completo ✓.

**El corte es por documento, no por modo de empresa** ✓: una venta que salió en papel mientras la empresa factura electrónico (la contingencia, cuando la DGII no estaba) **sí** va a la 607, porque a la DGII nunca le llegó un e-CF de esa venta ✓.

**La regla que quedó escrita**: una factura de consumo es nominativa desde el umbral (250.000) y **el resumen existe por debajo** → es el mismo corte que usa el RFCE (\`BuyerTaxIdPolicy.NominativeFrom\`) ✓, así que no se inventó ninguna constante ✓. El crédito fiscal (B01) va siempre al detalle, que nombra siempre al comprador ✓.

**Lo que sigue igual**: la fila sigue hablando solo de lo que el dominio tiene ✓ y el TXT es el que pone en cero los campos que no existen ✓ → **falta el TXT** (RD3) ✓.

### L11 — 2026-12-07 — RD3: el archivo de la 607

**Qué se construyó**: el archivo que se sube a la Oficina Virtual.
- \`Volterp.Application/Mappers/Sales607TextWriter.cs\` — **el layout del archivo, en un solo punto versionado**: el delimitador (\`|\`), el separador de línea, el formato de las fechas (\`AAAAMMDD\`), el de los montos (\`0.00\`, con cultura invariante para que el punto sea el punto) y el de los códigos (\`01\`..\`06\`) ✓. El writer proyecta la fila de 23 campos a la línea, en el orden del instructivo ✓.
- \`Sales607TextDto\` — el nombre del archivo y su contenido ✓.
- \`DgiiReportService.GetSales607TextAsync\` — el pipeline carga **una sola cosa**: el período con el RNC del contribuyente (\`Filing\`), lo valida (año, mes y RNC) y arma el archivo ✓.
- \`DgiiReportsController\` — \`GET api/dgii-reports/sales-607.txt?year=&month=\` devuelve el archivo con el nombre que la OFV espera (\`DGII_F_607_<RNC><AAAAMM>.TXT\`) ✓.

**El layout, y de dónde sale**: el instructivo oficial documenta las **casillas** (23, en su orden); la **forma del archivo** la produce la macro de Excel que publica la DGII. Las dos guías del formato (la del 606, para los contadores, y la del 607) coinciden: TXT delimitado por pipes, una línea por comprobante, 23 columnas, fechas \`AAAAMMDD\`, montos con punto y sin separador de miles, y sin BOM ✓ → así queda implementado, con el layout **aislado en un solo punto versionado** (\`LayoutVersion\`) para que la diferencia con la plantilla oficial se corrija en un lugar ✓.

**Lo que NO se hizo**: bajar la plantilla oficial y compararla con el layout ✓ (pendiente, con el riesgo 3 del plan ✓) → hasta ese momento el archivo es conforme a las guías y al instructivo de las casillas, y **nadie lo ha subido a la OFV** ✓.

**Una regla que quedó escrita en el código**: los montos van con **cultura invariante** → el punto decimal es el punto, aunque la máquina hable en español ✓ (si saliera una coma, la OFV rechaza la línea) ✓.

### L12 — 2026-12-07 — RD5b: el tipo de anulación y el día en que se anuló

**Qué se construyó**: los dos hechos que la 608 pide y que el dominio no tenía.
- \`Volterp.Domain/Enums/AnnulmentType.cs\` — los **diez** tipos de anulación de la 608, con el número de casilla como valor (1 a 10) ✓.
- \`Sale\` — \`AnnulmentType\` y \`AnnulmentDate\` (el **día de negocio** en que se anuló, no el instante UTC) ✓, y \`Void(reason, annulmentType)\` los deja ✓.
- \`VoidSaleRequest\` — lleva el tipo ✓ (el front **no llama hoy al void** → no se rompe nada del front ✓).
- \`SaleService\` — el guard: un tipo que no sea uno de los diez → \`Left\` ✓ (el mismo patrón que la forma de pago ✓).
- La migración \`AddSaleAnnulmentFacts\` — **dos columnas nullable** (\`AnnulmentType\`, \`AnnulmentDate\`) → **las ventas que ya están no se tocan** ✓.

**Por qué el día y no el instante**: el comprobante anulado va en la 608 **del mes en que se anuló**, no del mes en que se emitió → hace falta el día, no la fecha y la hora ✓.

**El hueco que queda anotado**: la anulación del e-CF **ante la DGII** (el web service) no está cableada → la 608 declarará las anulaciones que el sistema conoce (las ventas que el operador anuló) ✓, y eso se dice en el Log de la unidad ✓.

**Verificación**: RED observado (el enum, el constructor del request y la migración no existían) → 60 verdes en el foco → suite completa del back ✓.

### L13 — 2026-12-07 — RD5: la 608, y lo que encontró el verificador del TXT

**Qué se construyó (la 608)**:
- \`Sales608SourceDto\`, \`Sales608RowDto\` y \`Sales608TextDto\` — los tres DTOs ✓.
- \`Volterp.Application/Mappers/Sales608TextWriter.cs\` — el layout de la 608 en un solo punto versionado (\`DGII-608-INSTRUCTIVO-2026-03\`): tres campos por línea, \`|\`, la fecha \`AAAAMMDD\`, el tipo de anulación con dos dígitos ✓, y el nombre \`DGII_F_608_<RNC><AAAAMM>.TXT\` ✓.
- \`DgiiReportRepository.GetSales608SourcesAsync\` — los documentos **anulados** cuyo \`AnnulmentDate\` cae en el mes (el electrónico y el de papel) ✓.
- \`DgiiReportService.GetSales608RowsAsync\` y \`GetSales608TextAsync\` — el mes con el RNC del contribuyente, validado ✓.
- \`GET api/dgii-reports/sales-608.txt?year=&month=\` ✓.

**Lo que encontró el verificador del TXT (riesgo 3 ✓)** — siete puntos, **seis OK**: los 23 campos en el orden del instructivo (comprobados byte por byte ✓), los formatos (fechas, montos con cultura invariante, códigos de dos dígitos, RNC sin guiones, sin BOM ✓), los campos que el dominio no tiene en cero ✓, **la suma de las casillas de pago da el total de la factura** ✓, el lector solo trae el papel del mes ✓ (una venta con e-CF, una de otro mes, una pendiente y una comercial quedaron fuera ✓) y el corte de 250.000 ✓ (249.999,99 fuera; 250.000 dentro ✓).

**El punto que el verificador marcó como problema era un error del encargo, no del código**: se le pidió contrastar el nombre del archivo con \`DGII_F_607_<RNC><AAAAMM>.TXT\` (sin guion bajo) mientras el **instructivo oficial** (pág. 10) dice *"Nombre de Archivo = ...DGII_F_607_130000000_201807.TXT"* → **el código está bien** ✓.

**Lo que sí se corrigió**:
- **El doble reporte de la contingencia** (P3): una venta en papel cuyo comprobante fue **reemplazado por un e-CF** no entra en la 607 → el e-CF es el comprobante válido y la DGII ya lo tiene ✓ (lo prueba un test sobre SQLite ✓).
- **El módulo del resumen de consumo** (P2): ahora lleva el **ITBIS** además del conteo y el monto ✓; los otros tres campos del módulo (ISC, otros impuestos y propina) no existen en el dominio y los entra el contador en la OFV ✓.
- **La versión del layout** (P7): ahora nombra el instructivo que el código cita (\`DGII-607-INSTRUCTIVO-2025-12\` y \`DGII-608-INSTRUCTIVO-2026-03\`) ✓.

**Lo que queda anotado sin cambiar** (asesorías del verificador, inalcanzables por la API ✓): un tipo de pago guardado a mano que no sea una casilla dejaría las siete casillas en cero (la suma no daría el total → la OFV rechaza la línea ✓), el \`Digits()\` quita las letras (un pasaporte las perdería ✓, hoy el tipo 3 no tiene caso de uso real ✓) y el RNC de la empresa no se valida como RNC (la API solo lo deja escribir con \`Rnc\` ✓).

### L14 — 2026-12-10 — la decisión del bien y del servicio (para la 606)

**Del dueño, textual**: "bueno es que no manejamos bienes por el momento estamos trabajando con almacen y productos aunque seria bueno crear una categoria para cuando el aporte es un servicio suplido por la empresa aparesca como un tipo prestado como servicio seria favorable pero no urgente."

**Qué significa**: la empresa trabaja con almacén y productos; hoy **no hay servicios** en la operación. El dueño quiere que exista la **categoría** para el caso de que la empresa supla un servicio (que aparezca como un tipo "prestado como servicio"), y lo califica de **favorable pero no urgente**.

**Lo que la 606 exige**: separar el monto de la compra en la **casilla 8 (servicios)** y la **casilla 9 (bienes)**.

**Consecuencia de diseño (decidida con esta decisión)**:
- Hoy el **100% es bien**: la casilla 8 va en cero y la casilla 9 lleva el total.
- El modelo **no hornea ese cero**: la línea de la compra lleva la clasificación (bien/servicio) con default **Bien**, así que el día que exista el primer servicio es **dato**, no un cambio de código. Se modela como columna en `PurchaseItem`, copiada del producto (como la tasa de ITBIS en la venta) → el histórico no se altera si después se reclasifica un producto.
- Lo **urgente** es el modelo (va en la misma migración de RD4b). Lo **no urgente** es la pantalla de la categoría en el catálogo: no se construye ahora.
- La clasificación de la **casilla 3** (tipo de bienes y servicios comprados, 11 valores) es otra cosa y no la decide esta entrada.

### L15 — 2026-12-10 — los documentos oficiales de los formatos de envío (bajados a `docs/`)

**Lo que se comprobó**: los instructivos de la **607, la 606 y la 608 no estaban en el repo**. Se verificó en `Volterp/docs/` (40 archivos, todos del e-CF), en **todas las ramas** del repo (nunca existieron), en `D:/source/my_projects`, en `ZynstormECFPlatform` (tiene la documentación del e-CF, pero su proyecto `Reports` está vacío), en `erp-mvp/docs/` y en Descargas/Escritorio/Documentos. La sesión anterior los **leyó de la web** y no los guardó.

**Lo que se bajó** (a `docs/`, **sin commitear**): los 8 documentos de la página oficial `dgii.gov.do/publicacionesOficiales/bibliotecaVirtual/contribuyentes/formatoEnvioDatos/` — `Guia-Informativa-Formatos-Envio-Datos.pdf` (mayo 2026, 10 pág.), `Paso-a-paso-envio-de-datos.pdf` (marzo 2026), `Instructivo-Formato-607.pdf` (dic 2025, 19 pág.), `Instructivo-Formato-608.pdf` (marzo 2026, 18 pág.), `Llenado-y-Envio-Formato-606.pdf` (28 pág.), `Instructivo-Llenado-y-Envio-Formato-606.pdf` (20 pág.), `Llenado-y-envio-Formato-607-Hasta-Abril.pdf` (17 pág.) e `Instructivo-Herramienta-Pre-validacion-Envio-Datos.pdf`.

**Lo que los instructivos confirman del código ya entregado** ✓: el nombre del archivo (el 607, pág. 10, muestra `DGII_F_607_130000000_201807.TXT`; el 608, pág. 10, muestra `DGII_F_608_00100000001_201805` → igual que `FileName()`), el orden y los 23 campos, el punto decimal, la casilla 7 en blanco, los ceros en lo que el dominio no tiene, y la versión del layout (`DGII-607-INSTRUCTIVO-2025-12` = diciembre 2025 ✓; `DGII-608-INSTRUCTIVO-2026-03` = marzo 2026 ✓).

**Lo que los instructivos abren** (riesgo 3): el formato pide un **"Encabezado del Formato"** (RNC o Cédula del contribuyente, período AAAAMM y cantidad de registros — máximo 65.000 en la 607 y 4.999 en la 608) y **nuestro TXT no escribe ninguna línea de encabezado**: `Sales607TextWriter.Write(rows)` devuelve solo las líneas de detalle, y el RNC y el período solo viajan en el nombre del archivo. Los instructivos **no dicen** si la macro escribe ese encabezado en el TXT (eso lo dice la macro) → pregunta abierta, con dos caminos: (a) bajar la "Herramienta de Envío Formato 607" del portal (*Herramientas → Formularios → Formatos Envíos de Datos*; es un ZIP con macros) y leer la macro, o (b) pasar nuestro TXT por la **herramienta de pre-validación de la DGII** (*Herramientas → Formularios → Herramientas de Pre-validación*; aplica a 606, 607 y 608): se le adjunta el TXT y se pulsa "Verificar" → lista los errores. **El riesgo 6 (sin prueba contra la OFV) se cierra con esa herramienta**, no con un test.

**Hallazgo nuevo, anotado sin ejecutar** (regla: el plan es la guía; un hallazgo de la norma se anota y espera el visto bueno del dueño): la guía oficial lista el **formato 609 — Pagos por Servicios al Exterior** (mensual, día 15) y el "Paso a paso" de marzo 2026 cubre "606, 607, 608 y 609". No está en el alcance de esta feature (el dueño fijó "solo los reportes": 607, 608, 606 y el RFCE) → queda anotado, no se implementa.

### L16 — 2026-12-10 — el encabezado del TXT: decisión del dueño

**Del dueño, textual**: "vamos hacerlo como pide la DGII con el encabezado asi estamos correctos. y avancemos no podemos perder mas tiempo estamos retrasados".

**Qué se decidió**: el TXT de la 607 y el de la 608 **llevan la línea de encabezado** que pide el instructivo (RNC o Cédula del contribuyente, período `AAAAMM` y cantidad de registros), escrita con el mismo delimitador de las líneas de detalle: `RNC|AAAAMM|CANTIDAD`, y la cantidad es igual al número de líneas de detalle del archivo.

**Qué se sabe y qué no**: el instructivo documenta los **campos** del encabezado, no la **forma** de la línea en el TXT (eso lo define la macro del Excel que publica la DGII) → la forma se lleva en el **mismo punto versionado del layout** (`Sales607TextWriter` / `Sales608TextWriter`), donde se corrige en una línea si la macro o el pre-validador dicen otra cosa. Se anota otra vez que el **riesgo 6** (sin prueba contra la OFV real) se cierra con la **herramienta de pre-validación** de la DGII, no con un test.

**Alcance**: RD8 (los dos writers, el servicio y los tests). No se tocan las líneas de detalle ni el nombre del archivo.
### L17 — 2026-12-10 — la forma de la 606: qué es de la compra y qué es de la línea

**Cómo se reparte la línea del TXT**: el formato 606 es **una línea por NCF de la compra**, no una línea por ítem. Entonces las casillas que describen **el comprobante** (1 RNC del proveedor, 2 tipo de id, 3 tipo de bienes y servicios comprados, 4 NCF, 5 NCF modificado, 6 fecha del comprobante, 7 fecha de pago, 17 tipo de retención de ISR, 18 monto de la retención, 23 forma de pago) viven en la **compra**, y las que describen **la operación** (8 monto en servicios, 9 monto en bienes, 10 total, 11 ITBIS facturado) se **agregan** desde las líneas de la compra.

> **Corrección (2026-12-10, misma sesión)**: la casilla 3 (tipo de bienes y servicios comprados, los 11 valores) **es del comprobante**, no de la línea. Clasifica la compra entera —un NCF es una sola naturaleza— y por eso la compra la lleva en un solo campo. Si una compra mezcla bienes y servicios, el contador la separa en dos compras con dos NCF. La **línea** lleva lo que reparte el monto: la clasificación bien/servicio (casillas 8 y 9) y la tasa de ITBIS (casilla 11).

**Qué se guarda y qué se calcula**:
- En la **compra**: el NCF, el NCF modificado, la fecha del comprobante, la forma de pago, la fecha de pago, el **tipo de bienes y servicios comprados** (casilla 3, los 11 valores del instructivo), el tipo y el monto de la retención de renta, el ITBIS retenido, el ITBIS al costo, el ITBIS por adelantar, el ISC, los otros impuestos y la propina.
- En la **línea de la compra**: la tasa de ITBIS (**copiada del producto**, como la venta copia `SaleItem.TaxCode`) y la clasificación **bien/servicio** (default **Bien**, por L14).
- El **proveedor**: su RNC o cédula (casillas 1 y 2); el **tipo de identificación** (1 RNC, 2 cédula) **no se guarda**: se deriva con `Rnc.TryParse` en la lectura, igual que la 607 deriva el tipo del comprador.
- Los montos de las casillas 8, 9, 10 y 11 **se calculan en la lectura** a partir de las líneas (la suma de las líneas de servicios → casilla 8; la de las de bienes → casilla 9). **Esta unidad no cambia cómo se precifica ni cómo se muestra una compra**: los totales de la compra no se tocan.

**El principio de la foto**: la línea guarda una **copia** del dato (la tasa, la clasificación) → si mañana se reclasifica un producto o se le cambia la tasa, **el histórico no se mueve**.

### L18 — 2026-12-10 — el corte de la rama y cómo se entrega

**Estado de la rama**: `feature/reportes-dgii` va **15 commits adelante de `origin/development`** (≈115.900 líneas escritas, PDFs y archivos de bloqueo excluidos). La rama **pasó con holgura** el corte de ~400 líneas por unidad de trabajo → no se puede entregar como un solo pull request: nadie lo revisa.

**La estrategia de entrega que se aplica**:
1. La feature se construyó como **una unidad de trabajo por commit** (RD2, RD2b, RD2d, RD2e, RD3, RD5b, RD5, y ahora RD8, RD4b, RD4) → cada commit es una unidad revisable por sí sola, con sus tests y su plan al lado.
2. Si la entrega es un **pull request**, va como **PRs encadenados** (uno por unidad, en orden), no como uno solo.
3. Si la entrega es un **merge**, el dueño decide el corte; la rama no se reorganiza sin su visto bueno.

**Lo que el dueño tiene que decidir**: cómo se entrega la rama (merge directo, PRs encadenados, o revisión larga) y si los PDF oficiales que se bajaron hoy entran al repo (26 MB, el repo ya tiene 17 PDF de la DGII en `docs/` → la convención dice que sí).

**Nota**: el plan y los documentos se commitearon aparte del código (`docs(reportes-dgii)` y `docs(dgii)`) para que el commit del código de RD8 se pueda leer sin el ruido de 26 MB de binarios.

### L19 — 2026-12-10 — la verificación independiente de RD8 y lo que quedó abierto

**Verificador independiente** (riesgo item 3: el formato del TXT es un contrato que consume la OFV) contra el instructivo oficial: **veredicto "ship"**. Los siete puntos (encabezado presente y correcto, la cantidad es la verdad, el encabezado no puede derivar del nombre del archivo, el detalle no cambió, los formatos, los tests y el alcance) dieron **OK**.

**Lo que el verificador probó y no es solo "leer el diff"**: compiló la **versión base de los writers** en un scratch y comparó la salida **byte por byte** → el detalle y el nombre del archivo son idénticos a la base ✓. También probó con un RNC con guiones (`1-01-23456-3` → `101234563` en el encabezado y en el nombre), con un mes sin ventas (`101234563|202611|0`), bajo una cultura con coma (el punto se mantiene), sin BOM, sin salto suelto y sin separador al final.

**El hueco que encontró** (cerrado después): ningún test fijaba el mes vacío ni una cantidad mayor que dos → una mutación que rompiera el encabezado solo en el caso sin filas pasaba la suite entera.

**Lo que queda abierto y NO es de esta unidad**:
- **Los máximos del instructivo** (65.000 registros en la 607, 4.999 en la 608) **no los impone el código**: el servicio conoce las filas y ahí corresponde la guarda, con la constante al lado de `LayoutVersion`. Queda anotado para RD4 (donde la 606 tiene su propio máximo de 10.000).
- **La confirmación contra la macro y el pre-validador** (riesgo 6) sigue abierta: la forma de la línea del encabezado es la decisión de L16 y la define la macro del Excel de la DGII, que no está publicada como documento.
- La forma del encabezado está aislada en **un método por writer** (`Header()`), no en un punto común → una corrección es una línea **en cada uno de los dos writers** más los cuatro literales de los tests.

**Artefactos del verificador** (para borrar si sobran): `/tmp/tmp.8P5Srqi5XT`, `/d/vtmp/tmp.Mq10woex4H`, `/d/vtmp/tmp.2m6SrqjFov` (este último tiene las pruebas de sonda y una copia congelada de los writers anteriores: **no se commitean**, un test no lleva una copia de un commit pasado).

### L20 — 2026-12-10 — el mapa de las otras ramas: qué no se pisa

**Del dueño**: "analices lo que debemos hacer y tratar de no pisar los cambios de otras ramas".

**Lo que hay sin mergear** (verificado con `git diff-tree` sobre cada rama):

- **BACK**: una sola rama con trabajo sin mergear: `wip/rfce-y-bugs-2026-11-21` (`595567a`, 1 commit, 24 archivos) → **el RFCE (T29c) y los arreglos de la venta**. Todo lo demás (contabilidad, UX12, el carril de mercado) **ya está en `development`** → no hay nada que pisar.
- **FRONT**: dos ramas: `feature/multi-role-contract` (1 commit: el usuario tiene muchos roles) y `wip/carrito-y-factura-comercial-2026-11-21` (1 commit: el carrito del POS y la factura comercial).

**El único choque en el back**: `Volterp.Application/Services/SaleService.cs`, que tocaron los dos lados — **en zonas distintas**: nuestra feature (RD2b) pone la validación de los enums de la 607 (`Enum.IsDefined`) y la asignación de la forma de pago y el tipo de ingreso; el wip arregla el lookup de productos repetidos y la factura comercial sin comprobante → sin conflicto de texto ni de sentido.

**Lo que sale del análisis**:

1. **RD6 no se reimplementa**: el RFCE **ya está escrito** en el wip (el mapper, el cliente DGII, el writer XML y sus tests). La unidad es **traer ese commit a esta rama** (`git cherry-pick 595567a`) y revisarlo/adaptarlo → el trabajo del dueño no se duplica ni se pierde, y el merge futuro no choque.
2. **La 606 lee el e-CF recibido, no lo toca**: el lector de las compras trae los comprobantes electrónicos adquiridos (`ReceivedElectronicInvoice`) **en solo lectura** → el módulo del e-CF (`Volterp.ElectronicInvoicing`) **no se modifica**. Si alguna vez hace falta **enlazar** un e-CF recibido con una compra, eso sí es un cambio del módulo del e-CF y tiene que estar justificado aquí antes de hacerlo.
3. **El front sale de `development`, NO de las ramas sin mergear** (corrección del 2026-12-10, mi error): `feature/multi-role-contract` está **60 commits atrás** de `development` y su módulo de contabilidad **no tiene** `Balance`, `CostCenters`, `IncomeStatement`, `JournalEntries` ni `Periods` → construir sobre ella **perdería el módulo de contabilidad**, que es justo donde va la unidad. **La base es `development`.** El conflicto con las dos ramas sin mergear se evita **dejando nuestros cambios lejos de los suyos**: en `src/domain/types/index.ts` el cambio de ellos es el `role`/`roles` de los tipos del **usuario** y el nuestro son los campos contables de la **venta** y la **compra** (en su propio lugar del archivo); en los i18n los nuestros van en el namespace `contabilidad.*` y los de ellos en auth y ventas. El merge final es casi sin conflicto y **el orden lo decide el dueño**.

### L21 — 2026-12-10 — las dos reglas de la API de compras

**Lo que entró (RD4c)**: el request de create y de update de la compra lleva el NCF, el NCF modificado, la fecha de pago, la forma de pago y el tipo de compra; el request de la línea lleva el bien/servicio y **no** la tasa (esa la gana la copia del producto); los DTOs devuelven todo; el proveedor lleva su `TaxId` validado con el VO `Rnc` (vacío = "sin identificación", no error).

**Regla 1 — el update conserva**: un request que trae un hecho lo reemplaza y uno que **no** lo trae **conserva** el que la compra ya tenía. El motivo: el front viejo no manda estos campos y no debe borrarlos (la misma regla que usa la venta con el tax id del comprador). Consecuencia: un hecho fiscal no se puede dejar en blanco por la API (haría falta un valor explícito). El `TaxId` del proveedor **sí** se borra si el request no lo trae, como hace el `ClientService` con el del cliente (dato maestro, no hecho de un documento).

**Regla 2 — la foto del proveedor**: una compra **pendiente** sigue al proveedor (se recalcula con su `TaxId` actual en cada update); una compra **completada conserva** la foto con la que se hizo. El worker **comprobó** (no suponer) que una compra completada sí se puede actualizar: `PurchaseService.UpdatePurchaseAsync` no tiene guarda de estado y `Purchase.Complete()` solo protege la transición.

**El NCF se valida en el servicio** (11 o 13 posiciones alfanuméricas, tras `trim`) porque el dominio **no tiene value object de NCF** y `Volterp.Domain` no estaba en la superficie de la unidad → la regla vive en un helper privado (`IsAnNcf`) y el `ModifiedNcf` se valida con la misma.

**Lo que no se hizo a propósito**: la tasa de la línea **no** viaja en el `PurchaseItemDto` (el encargo no la pedía y el `ProductDto` ya lleva la tasa) → si el front la necesita en pantalla, es un añadido de RD4d.

### L22 — 2026-12-10 — el patrón de una migración (siempre el mismo)

**Del dueño**: "usa siempre el mismo patron".

**El patrón, en cinco pasos y siempre en este orden**:

1. **El SQL antes de tocar la base**: \`dotnet-ef migrations script <migración anterior> <migración nueva> --project Volterp.Infrastructure --startup-project Volterp.Api --configuration Release --no-build\` → se lee el SQL exacto y **se le muestra al dueño** antes de aplicar nada.
2. **El estado**: \`dotnet-ef migrations list\` con las mismas banderas → qué está aplicado y qué está pendiente.
3. **La aplicación**: \`dotnet-ef database update\` con las mismas banderas → aplica las pendientes.
4. **La verificación**: \`dotnet-ef migrations list\` → ninguna pendiente, y la **suite completa**: los tests de Postgres crean su **propia base desechable** (\`volterp_test_*\`, \`volterp_t47_probe_*\`) y la borran al final, y el de la cadena aplica todo, hace el \`Down\` y lo re-aplica → **la migración queda probada en Postgres de verdad**.
5. **El patrón de la migración misma**: el default va **en el modelo** (\`HasDefaultValue(...).ValueGeneratedNever()\`) y la migración siembra **un valor que es una casilla del formato o un valor del dominio** (nunca un 0 huérfano) → y las columnas que no existen en el dominio quedan **nullable**.

**Las banderas, siempre iguales**: el \`dotnet-ef\` por su **ruta absoluta** (\`C:\\Users\\HANCER MERCEDE\\.dotnet\\tools\\dotnet-ef.exe\`), con \`USERPROFILE\`, \`NUGET_PACKAGES\` y \`PATH\` exportadas, \`--project Volterp.Infrastructure --startup-project Volterp.Api --configuration Release --no-build\`. El **Release** es obligatorio: con el API corriendo, \`bin/Debug\` está bloqueado y la herramienta carga el assembly viejo (la migración sale contra el modelo viejo y da 39 rojos). Y el build en Release tiene que estar **hecho antes** de preguntar por los cambios pendientes: \`has-pending-model-changes\` lee el snapshot **compilado** y, si el snapshot se reescribió después del build, reporta cambios fantasma y un segundo \`migrations add\` vuelve a agregar la columna.

**Lo que se aplicó el 2026-12-10** (con la base del dueño arriba, \`Host=localhost;Database=volterp\`): las 3 migraciones pendientes, en orden y limpias: \`AddSalePaymentMethodAndIncomeType\`, \`AddSaleAnnulmentFacts\` y \`AddPurchaseFiscalFacts\`. Son **13 \`ALTER TABLE ADD COLUMN\`** y **3 filas** en \`__EFMigrationsHistory\`: **ninguna fila de datos se inserta ni se borra** (en Postgres 11+ el \`ADD COLUMN ... DEFAULT\` es metadato puro: no reescribe la tabla).

### L23 — 2026-12-10 — el wip del RFCE entra a la rama

El RFCE (T29c) **ya estaba escrito** por el dueño en `wip/rfce-y-bugs-2026-11-21` (`595567a`: el mapper, el cliente DGII, el XML y sus tests) y nunca se mergeó. **Traerlo es mejor que reimplementarlo**: su trabajo no se duplica ni se pierde, y el merge futuro no choca.

**Cómo entró**: `git cherry-pick -n 595567a` (sin commit) → **20 archivos**. Los **4 conflictos** se resolvieron a mano:
- Los **dos planes** (`electronic-invoicing.md` y `facturacion-ux.md`): ganó la versión de `development`, porque la del wip es vieja (el wip es del 22-11 y el plan siguió creciendo).
- **`SaleService.cs`**: se quedaron **las dos** cosas — la bandera `sale.IsCommercialInvoice = true;` (trabajo del 23-11, posterior al wip) **y** el retorno temprano del wip (una factura comercial sale sin comprobante fiscal y no se rechaza). El wip no conocía la bandera porque es anterior.
- **`SaleServiceTests.cs`**: el constructor con **cinco** argumentos (el del wip tiene tres: el servicio creció dos dependencias).

**Lo que el RFCE es**: la recepción del resumen de la factura de consumo (la del B02 menor a RD$250,000) por su propio camino contra la Oficina Virtual, en vez de la 607.

### L24 — 2026-12-10 — el patrón del build (para no pagar el proyecto entero)

El dueño: "hay que optimizar los builds" → el proyecto ya está grande y cada verificación estaba pagando el **grafo entero** (API + dominio + aplicación + infraestructura + e-CF + herramientas), y la suite del front tarda 5 minutos con un solo worker.

**El patrón, siempre en este orden**:
1. **Se construye solo el proyecto que cambió**: `dotnet build Volterp.Application` (o el que corresponda) — **nunca la solución entera**.
2. **El proyecto de tests se construye sin recompilar sus referencias**: `dotnet build Volterp.Tests --no-restore -tl:off -p:BuildProjectReferences=false` → usa los DLL recién construidos y no vuelve a compilar el API, el dominio y la infraestructura.
3. **Los tests corren sin build**: `dotnet test Volterp.Tests/Volterp.Tests.csproj --no-build --filter ...` → el arranque es de segundos.
4. **La suite completa, una sola vez al final de la unidad** (con el build ya hecho).
5. `--no-restore` siempre: el restore ya está hecho y `dotnet restore` falla en esta máquina.
6. En el **front**: durante las iteraciones, solo los tests del archivo que se toca (`npx vitest run <archivo> --pool=forks --maxWorkers=1`), y **la suite entera una vez al final**, con un solo `npx tsc -b --noEmit`.

**El orden importa**: con `--no-build` los tests usan el DLL viejo si no se construyó antes (la trampa de "el assembly viejo"), por eso el paso 1 va antes del 2 y del 3.

**Y en la práctica**: una verificación **sí bloquea** a la otra. El 2026-12-10, con el worker del back construyendo y la suite del front corriendo a la vez, la suite del front tardó **14m45s** (en vez de 5) y un test que **pasaba en isolation** murió por timeout de 5s → **no es un defecto del código, es la máquina saturada**. La regla que queda: **una máquina, una verificación**. Mientras el back construye, el front **no** corre vitest (y al revés): se escribe código, se lee, se resuelve un conflicto de git.

### L25 — 2026-12-10 — lo que la verificación de la 606 dejó abierto, y cómo se cerró

**La 606 quedó completa** con dos correcciones que encontró la revisión de la unidad de las compras recibidas como e-CF:
1. **Un e-CF comercialmente rechazado no se radica**: un documento que la DGII rechazó no está en pie → sale del archivo con su motivo, igual que una compra sin NCF o sin identificación de proveedor. La regla del archivo es que **una línea inválida rechaza el formulario entero**, así que lo que no se puede radicar no entra.
2. **`IndicadorMontoGravado=1`**: el documento electrónico puede decir que sus montos **ya incluyen el ITBIS**, y la 606 pide el monto **sin impuestos** → la base de la línea es el monto dividido por uno más la tasa, y el ITBIS es la tasa de esa base.

**Lo que quedó para la unidad siguiente (RD4g)**: la pantalla del período del front necesita del back las filas del 608 y del 606 (hoy solo hay endpoint de filas para la 607) y el **resumen del período** con **qué falta**: las compras y los documentos electrónicos que quedaron fuera del archivo y por qué. El motivo de los excluidos ya viaja en el modelo de lectura (`ExcludedReason`) pero **no llega a la API** porque el servicio y el controller no estaban en la superficie de la unidad.

**Y una decisión del dueño que quedó anotada sin ejecutar**: el e-CF **rechazado comercialmente** se reportaba igual (la especificación solo nombraba la firma como puerta) → corregido en la unidad RD4f con la regla de arriba.

### L26 — 2026-12-10 — la API del resumen del período, y dos decisiones que dejó

**Lo que entró (RD4g)**: tres rutas nuevas — `GET api/dgii-reports/sales-608`, `GET api/dgii-reports/sales-606` y `GET api/dgii-reports/summary` — con el mismo permiso (`ReportsRead`), la misma validación del período y del RNC del contribuyente, y la misma forma de respuesta que la 607. El **resumen** lleva el contribuyente, el período, y por cada formato cuántos registros tiene el archivo y cómo se llama; y **qué falta**: las compras y los documentos electrónicos que quedaron fuera, cada uno con su motivo.

**Los conteos del resumen se reusan** de los del archivo (`Split`, `RowsOf`, `BuildRows`): no se recalculan aparte, así que el resumen no puede decir una cosa y el archivo otra.

**Dos decisiones que dejó y que conviene revisar**:
1. **El período de un e-CF que no se puede radicar** es el mes en que **la ERP lo recibió** (`ReceivedAt`), no el de emisión: un documento que no lee no tiene fecha de emisión confiable.
2. **Los motivos viajan como códigos** (`missing-fiscal-document`, `missing-supplier-identification`, `document-does-not-read`, `commercial-approval-rejected`) y el front los traduce → si se prefiere el texto, es un cambio de una línea en el servicio.

**Lo que el front tiene que hacer después**: llamar las tres rutas y traducir los códigos → el aviso de "rows not published" del 608 y del 606 desaparece.

### L27 — 2026-12-10 — la verificación independiente de la 606: ship, con tres cosas por cerrar

El verificador independiente (riesgo item 3) devolvió **ship**: las 23 casillas en el orden del instructivo, el encabezado, el nombre del archivo y los formatos coinciden; las cuatro exclusiones y sus motivos están bien; la puerta del e-CF (la firma, el rechazo comercial, la base con el ITBIS ya incluido) está bien; una línea por documento; y el alcance está limpio (nada del módulo del e-CF ni de los writers del 607 y el 608).

**Lo que encontró y se está cerrando (unidad RD4h)**:
1. **La forma de pago de un e-CF recibido sin compra en la ERP** salía **vacía**, y la casilla 23 no admite blanco (solo la 7 lo admite) → por la regla del archivo, una línea inválida lo rechaza entero. **Decisión**: el `TipoPago` del documento firmado es **el mismo hecho en otro vocabulario** (Contado → `01` Efectivo, Crédito → `04` Compra a crédito) y la compra de la ERP sigue mandando cuando existe. No se inventa un valor para los demás.
2. **El NCF modificado de una nota de crédito o débito recibida** (tipos 33 y 34) no se reportaba (la casilla 5 vacía) → el documento firmado lo trae (`InformacionReferencia/NCFModificado`, que el lector del e-CF ya expone) → se lleva a la fuente de la 606.
3. **Tres tests de regresión que nada fijaba**: el encabezado con guiones (hoy todos los tests escriben el contribuyente sin guiones → quitarle el `Digits()` pasaría la suite entera), **el orden de las columnas** (la fixture deja las casillas 11-15 y 17-21 todas en `0.00` → intercambiar dos columnas pasaría) y **el nombre de la descarga** (`FileDownloadName`, que no lo menciona ningún test y es lo que la OFV espera).

**Lo que queda como aviso, no como defecto**: la **casilla 15** (ITBIS por adelantar) se escribe en `0.00` y la OFV la calcula como 11 − 14 → hay que confirmar que la recalcula y no la valida; un e-CF recibido sin compra en la ERP reporta el **tipo de compra 9** siempre (el default del modelo, es del contador); y el lector trae **todos** los e-CF recibidos de la empresa en cada reporte (correcto, pero es O(documentos) por archivo).

### L28 — 2026-12-10 — el front de la pantalla del período: las tres filas y qué falta

**La pantalla del período ya lee los tres formatos y el resumen**: las filas del 607, del 608 y del 606, el conteo de registros de cada archivo y su nombre, y **qué falta**: las compras y los documentos electrónicos que quedaron fuera del archivo, con el motivo **traducido a palabras** (el código crudo nunca llega a la pantalla). El aviso de "rows not published" del 608 y del 606 **desaparece**.

**Los motivos se traducen con un mapa fijo de los cuatro códigos**; un código que el front no conoce se muestra tal cual en vez de esconderse.

**Un arreglo del padre al revisar el cambio**: el store pedía las cuatro respuestas del período en un `Promise.all` → si fallaba el resumen (una ruta **nueva**), **desaparecían también las filas del 607**, que antes sí se veían → ahora cada respuesta llega por separado (`Promise.allSettled`), lo que sí responde se muestra, y un test lo fija.

**Lo que la tabla de la 606 muestra hoy**: 12 de las 23 casillas (las que el modelo lleva hoy: proveedor, tipo de compra, documento, fechas, servicios, bienes, total, ITBIS y forma de pago) → las retenciones (ITBIS retenido, proporcionalidad, renta, ISR, ISC y propina) vienen en null del back y no son columnas.

### L29 — 2026-12-10 — el motivo nuevo que el back añadió y el front tuvo que traducir

El cierre de RD4h añadió un **quinto motivo** de exclusión: `missing-payment-method` (el documento recibido no dice cómo se pagó la compra). El front traduce los motivos con un mapa fijo → sin esta entrada, el contador habría visto el **código crudo** en pantalla. Se añadió a la unión de tipos, al mapa de la pantalla, a los dos idiomas y al test que exige que cada motivo tenga sus palabras en es y en.

**El API del resumen creció** también con un `documentDate` nullable en la lista de los documentos electrónicos que quedaron fuera (el día en que se emitieron, cuando el documento se lee) → el front puede mostrarlo cuando quiera.

### L30 — 2026-12-10 — toda fecha del modelo llega a la base como UTC

**El defecto que el dueño vio en producción**: la pantalla del período del front llama a los lectores de los reportes de la DGII y uno de ellos reventó con `Cannot write DateTime with Kind=Unspecified to PostgreSQL type 'timestamp with time zone', only UTC is supported.` El culpable es el lector de los documentos electrónicos que quedaron fuera de la 606: filtra `ReceivedElectronicInvoice.ReceivedAt` (una columna `timestamp with time zone`) con el período del reporte, y el período llega como `DateOnly` → EF lo convirtió con `ToDateTime(TimeOnly.MinValue)` (Kind=Unspecified) y Npgsql rechazó el parámetro ✓. **Los otros lectores no tenían el problema**: la 607, la 608 y la 606 filtran `BusinessDate` y `AnnulmentDate`, que son **días** (columnas `date`) ✓. Y SQLite no tiene `timestamp with time zone`, que es por eso que los tests de los reportes (todos sobre SQLite) nunca lo vieron ✓.

**Lo que se construyó**:
- `Volterp.Infrastructure/Data/VolterpDbContext.cs` — `OnModelCreating` aplica un tercer paso (`ApplyUtcDateTimeConverters`): toda propiedad `DateTime`/`DateTime?` del modelo recibe un conversor de valor que re-etiqueta la fecha como UTC (`DateTime.SpecifyKind(value, DateTimeKind.Utc)`) al entrar y al salir. Es la última línea de defensa: una fecha que llega a la base por un camino que nadie pensó se guarda como UTC en vez de matar el pedido ✓.
- `Volterp.Infrastructure/Repositories/DgiiReportRepository.cs` — el lector de los documentos que quedaron fuera de la 606 filtra con instantes en UTC (`from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc)`), con el extremo superior en el primer instante del día siguiente al período, para que el último día del período quede dentro ✓. **El arreglo explícito no reemplaza el conversor**: deja el comportamiento a la vista, y el conversor lo cubre aunque alguien escriba otra consulta mañana ✓.
- **El borde**, donde las fechas que llegan de un pedido todavía no se re-etiquetaban: el vencimiento de los rangos autorizados (el electrónico y el normal, en el DTO y en la actualización del servicio), la ventana de contingencia de la empresa y las fechas del proveedor (el `CreatedAt`/`UpdatedAt` de la creación y el `DateTime.Now` de la actualización, que era una fecha **local** y que Npgsql también iba a rechazar) ✓.

**Lo que toca el conversor**: los **76 instantes** del modelo (25 entidades): el `CreatedAt`/`UpdatedAt` de `AuditEntity` en todas las entidades que lo llevan, y las fechas propias del dominio — `AccountingPeriod.ClosedAt`/`ReopenedAt`, `AccountingTransaction.TransactionDate`, `ApiCredential.ExpiresAt`, `Company.ContingencyStartsAt`/`EndsAt`, `CompanyCertificate.ExpiresAt`, `ElectronicInvoice.SignedAt`/`SentAt`/`ReceivedAt`/`NextCheckAt`/`LeaseUntil`/`NextAttemptAt`/`SendNotBefore`, `ElectronicInvoiceSequence.ExpiresAt`/`AnnulledAt`, `Employee.HireDate`, `IssuedSeed.IssuedAt`/`ExpiresAt`/`UsedAt`, `NormalFiscalDocument.IssuedAt`, `NormalFiscalSequence.ExpiresAt`, `ReceivedElectronicInvoice.SignedAt`/`ReceivedAt`/`ApprovalDecidedAt`, `Sale.ModifiedAt`/`VoidedAt` y `User.LastLoginAt` ✓.

**Lo que se dejó quieto, y por qué**:
- Los **9 días** (`DateOnly`/`DateOnly?`): `AccountingPeriod.From`/`To`, el `BusinessDate` de la venta, la compra, el cliente, el producto y el asiento del diario, `Purchase.PaymentDate` y `Sale.AnnulmentDate` → van a columnas `date` y un `DateOnly` no tiene zona que re-etiquetar ✓ (un test lo fija: el test del modelo recorre el modelo y falla el día que alguien convierta un día).
- Los **convertores que ya estaban** (los enums como texto o como número, el `Email` como cadena) → no son fechas, y el conversor del modelo solo toca las propiedades `DateTime`/`DateTime?` ✓.
- Los **writers del TXT**, el módulo del e-CF y los writers de la 607, la 608 y la 606 → no se tocaron ✓.

**La migración**: **ninguna**. `dotnet-ef migrations has-pending-model-changes` (en Release, contra el snapshot compilado) dice *"No changes have been made to the model since the last migration"*: un conversor de valor no es un cambio de esquema y el snapshot no lo carga, así que la cadena queda como está y **no** se agregó una migración sin operaciones ✓.

**Verificación**: RED observado (el error exacto de Npgsql, con el nombre del test: `UtcDateTimeConverterAgainstPostgresTests.ADateThatArrivesWithoutATimeZoneIsStoredAndReadBackAsTheSameDay` y `DgiiReportRepositoryAgainstPostgresTests.TheReadersOfThePeriodRunAgainstPostgresAndBringTheRowsOfThePeriod`) → GREEN (los dos probes contra el Postgres de verdad, el test del modelo y los cuatro tests del borde) → **suite completa: 1621 tests, 1621 verdes, 0 rojos, 0 saltados** (los 10 tests que necesitan un Postgres **corrieron**, no se saltaron) ✓.

### L31 — 2026-12-11 — los cuatro seguimientos del verificador de RD4i

**Lo que dijo el verificador independiente** (veredicto *ship*, sin defecto, sobre `5fcff0d`): las cuatro cosas que dejó son de la misma clase de problema que la unidad recién cerró —un borde sin etiquetar, un borde del período sin test, una aserción que dependía de la máquina y un modelo sin conteos—, así que van en la misma línea de trabajo.

**1. Las dos rutas de creación que faltaban** (el mismo crash del dueño en producción: una columna `timestamp with time zone` que recibía una fecha sin zona):
- `CreateEmployeeDto.MapTo()` — el **create** del empleado: `HireDate = HireDate.AsUtc()` (el **update** ya lo tenía, en `EmployeeService.cs:78`).
- `AccountingTransactionService.CreateAsync` — el **create** de la transacción contable: `TransactionDate = req.TransactionDate.AsUtc()` (el **update** ya lo tenía, en la línea 95).
- Los dos con su test: el valor que entra al dominio lleva `Kind = Utc` y es el **mismo día** (el reloj no se mueve) ✓.

**2. Los bordes del período**: el lector de los documentos electrónicos que quedaron fuera de la 606 filtra con instantes en UTC (límite inferior inclusive, límite superior el primer instante del día siguiente). El único documento del test estaba en medio del período, así que una mutación `AddDays(1)` → `AddDays(2)` —o `from` → `from.AddDays(-1)`— pasaba la suite entera. Ahora hay un probe contra el Postgres de verdad (`DgiiReportRepositoryAgainstPostgresTests.TheEdgesOfThePeriodAreTheEdgesOfItsDays`): el **último instante del último día** está dentro, el **primer instante del día siguiente** está fuera, y el último instante del día anterior también ✓.

**3. "El reloj no se mueve" ya no depende de la máquina**: el test del modelo comparaba solo los ticks y nunca le daba al conversor un valor con `Kind = Local`. La mutación `value => value.ToUniversalTime()` da los mismos ticks que `SpecifyKind` para una entrada `Unspecified` **en una máquina que está en UTC** → en esa máquina la suite entera pasaba con la mutación. Ahora el conversor recibe un valor `Kind = Local` (la hora local de otra zona: cinco horas de diferencia con la de la máquina) y el test exige los **mismos ticks** y `Kind = Utc` → la mutación se muere en cualquier máquina cuyo reloj no sea el de UTC ✓ (en esta máquina, que está en -04:00, los ticks del conversor son `639324918000000000` y los de la mutación `639325062000000000`). Y el `Kind` de la salida se afirma en general, no solo los ticks ✓. **Lo que no se puede matar**: en una máquina en UTC, `ToUniversalTime()` es indistinguible de `SpecifyKind(v, Utc)` para las tres clases (ahí local = UTC), así que ningún test puede separar las dos implementaciones en esa máquina → es una propiedad de .NET, no del test.

**4. El modelo ahora dice quantos instantes y quantos días tiene**: el test fija los **76 instantes** y los **9 días** (los conteos que el verificador comprobó contra el snapshot) → el día que alguien agregue una propiedad, el test lo dice ✓. Y además fija el **tipo de columna** de cada uno: todo instante en `timestamp with time zone` y todo día en `date` ✓.

**El aviso de los parámetros del SQL crudo** (`@expiryCutoff` de `ElectronicInvoiceSequenceRepository` y de `NormalFiscalSequenceRepository`): se miró y **la premisa del aviso era falsa**: `now` es `DateTime.UtcNow` y la propiedad `Date` **conserva** el `Kind`, así que `now.Date` ya era un instante en UTC y llegaba a Npgsql como `timestamptz` → la comparación contra `ExpiresAt` ya era en UTC y no dependía de la zona del servidor ✓. Aun así se hizo **explícito** (`now.Date.AsUtc()`, los mismos ticks y el mismo `Kind` → **cero cambio de comportamiento**) con el comentario que dice qué significa el corte, y se añadió un probe contra el Postgres de verdad (`SequenceExpiryCutoffAgainstPostgresTests`) que fija el corte contra el **primer instante del día en UTC**: el rango que vence a ese instante todavía sirve, y el que venció ayer ya no ✓.

**Lo que no se tocó**: el conversor de `VolterpDbContext` (ni su comportamiento ni su forma), el lector de los reportes, el módulo del e-CF, los writers del TXT y la forma de los archivos ✓.

**Verificación**: RED observado (los dos tests del borde fallaron con el `Kind` que encontraron: `DateTimeKind.Unspecified` en vez de `DateTimeKind.Utc`) → GREEN (los 26 tests del foco, con los probes de Postgres **corriendo**, no saltados) → **suite completa: 1626 tests, 1626 verdes, 0 rojos, 0 saltados** (los 13 tests que necesitan un Postgres **corrieron**, no se saltaron) ✓.

### L32 — 2026-12-11 — el test del timbre del RFCE comparaba el código de seguridad crudo contra el escapado

**El síntoma**: `ElectronicInvoiceRfceTests.IssueAsync_WithAConsumptionInvoiceBelowTheLimit_RecordsTheTimbreOfTheSummary` (el archivo de tests del RFCE, `Volterp.Tests/Services/ElectronicInvoiceRfceTests.cs`) fallaba 1 de cada 5 corridas, y el motivo era siempre el mismo: la URL del timbre lleva el código de seguridad **escapado** (`Uri.EscapeDataString`, `Volterp.ElectronicInvoicing/Qr/EcfVerificationUrl.cs:60`) y el test lo comparaba contra el código **crudo** (`codigoseguridad=jveY/D` contra `codigoseguridad=jveY%2FD`).

**Por qué el código random**: el código de seguridad sale de la firma (`EcfSecurityCode.From`: los primeros seis caracteres del `SignatureValue`), que es base64 → trae `+` y `/` (el `=` del relleno no alcanza a los seis primeros) → **el test fallaba cuando la firma de esa corrida salía con `+` o `/`**.

**Lo que se corrigió (el test, no el código de producción)**: el escapado de la URL es lo correcto (una URL de QR tiene que llevar el código escapado) → **el módulo del e-CF no se tocó** ✓.
- El test del timbre ahora asserta **lo que la URL lleva de verdad**: el valor del parámetro `codigoseguridad`, descomprimido, es el código de la factura (el helper `TheValueOfTheParameter`) → no depende de los caracteres que le toquen al código ✓.
- Un test nuevo (`IssueAsync_WithAConsumptionInvoiceBelowTheLimit_EscapesTheSecurityCodeOfTheTimbre`) **fija** el código: firma un `SignatureValue` con `+`, `/` y `=` (`a/b+c=…`) → el código es `a/b+c=` y la URL tiene que llevar `codigoseguridad=a%2Fb%2Bc%3D` y **no** la forma cruda → el escapado queda probado en **cada** corrida, no solo cuando la firma random trae esos caracteres ✓.

**El resto del carril del e-CF**: se revisó el archivo entero y la carpeta de tests del módulo (`Volterp.ElectronicInvoicing.Tests`, con `Qr/EcfVerificationUrlTests.cs`, `Qr/EcfTimbreUrlTests.cs`, `Signing/EcfSecurityCodeTests.cs` y `Dgii/DgiiRfceClientTests.cs`): el patrón (comparar un código crudo contra una URL escapada, o depender del código random) aparece **una sola vez**, en el test corregido ✓ → los demás fijan el código (`BoXjC8`, `dcp79q`, `uabnyh`, `Buc%2BMq7`) o lo comparan contra sí mismo ✓.

**Verificación**: RED observado (el test nuevo con la forma vieja falla **siempre** con el código fijado: la URL lleva `codigoseguridad=a%2Fb%2Bc%3D` y el test pedía `codigoseguridad=a/b+c=`; y la forma vieja del test original falló **8 de 40** corridas) → GREEN (**30 corridas** del foco, **30 verdes, 0 rojas**, con los 2 tests del foco por corrida → 60 ejecuciones) → **suite completa: 1627 tests, 1627 verdes, 0 rojos, 0 saltados** (los tests que necesitan un Postgres **corrieron**, no se saltaron) ✓.

### L33 — 2026-12-17 — el dueño decide mergear a development, y lo que queda abierto

**La decisión**: el dueño revisó el tema de los topes (que vienen de los instructivos de la DGII) y decide **mergear la feature a `development`**. Los topes de la 607 y la 608 **no** son un defecto pendiente: quedan **fuera del alcance de esta feature por decisión**, para revisar más adelante — y en el log de la unidad que los encontró (L19) ya estaban anotados como deferidos con su lugar.

**Lo que se verificó antes de mergear** (ambos repos): `development` == `origin/development` (0/0); la rama es **fast-forward** en los dos (`development` es ancestro de la rama → sin conflictos y sin commit de merge); árbol de trabajo limpio; y la suite del back estaba verde en su último commit (1627/1627, L32 ✓).

**El merge**: back `Volterp` → `development`, **50 commits** (49 de la feature + el de esta documentación), 137 archivos, fast-forward sin conflictos; los 8 PDF de la DGII entran a `docs/` (25 en total). Front `erp-mvp` → `development`, **6 commits**: los 5 de la feature (RD2c, RD7 y la traducción del quinto motivo) más `b5344f2` — el fix del import que dejó `fd9c586` colgando (`useCallback` sin usar → `TS6133` → el front no compilaba). Las dos ramas quedan en pie.

**Verificación antes de mergear**: back con la suite verde en su último commit (1627/1627, L32 ✓). Front: `npx tsc -b --noEmit` → **exit 0** y los tests de la feature → **2 archivos, 21 tests, exit 0** ✓, corridos **con la máquina libre**. El primer intento dio un type-check roto y un worker de vitest que no llegó a arrancar: la causa fue el merge del back escribiendo 137 archivos **en paralelo** con los tests — la saturación que el propio plan ya tenía anotada en L24 ✓. Con la máquina libre, el mismo comando bajó de 11m32s a 1m08s ✓.

**Lo que el merge deja en los dos repos**: `development` adelante de `origin/development` (50 en el back, 6 en el front), sin push — el push es del dueño.

**Lo que el merge deja abierto — y que NO es trabajo pendiente**: el trabajo está hecho **contra los instructivos de la DGII**, que son la fuente: las 23 casillas de la 607 y de la 606 en su orden, la 3 de la 608, los formatos, el nombre del archivo, los campos del encabezado y los topes. Los cuatro puntos de abajo **no son tareas**: no hay implementación pendiente de ninguno de ellos.

1. **Riesgo 3/6 — la serialización del encabezado**: el instructivo documenta los *campos* del encabezado (RNC o Cédula, Período AAAAMM, Cantidad de Registros) y el código escribe esos (`RNC|AAAAMM|CANTIDAD`). Lo que el instructivo **no** dice es cómo la macro de Excel serializa ese encabezado dentro del TXT (si lo escribe y con qué separador): eso está en la macro, que no está publicada como documento, y **nadie subió un archivo a la OFV**. Lo cierra la *herramienta de pre-validación* de la DGII — y confirmaría el código, no el trabajo.
2. **El cuarto campo del encabezado de la 606** (hallazgo del 2026-12-17, **verificado con `pdftotext` sobre `docs/`**): el "Encabezado del Formato" del **607 vigente** y del **608** pide tres campos (RNC o Cédula, Período AAAAMM, Cantidad de Registros), pero el de la **606** pide **cuatro**: los tres más el **"Total Monto Facturado"**, que se calcula automático con la casilla 10 "Monto Facturado" (sin el ITBIS incluido). El código escribe `RNC|AAAAMM|CANTIDAD` — tres — en los tres formatos → **o al 606 le falta ese campo, o el encabezado no viaja en el TXT** (la macro no lo escribe). El verificador de RD8 comprobó el encabezado de la 607 y la 608 y dio *ship* (ahí los tres campos coinciden); **el punto abierto es el de la 606**. **No es un defecto conocido**: es el mismo punto del 1, con la misma vía de confirmación.
3. **Los topes de registros**: la 606 tiene el suyo aplicado (`Sales606TextWriter.MaxRecords = 10_000`, con la guarda en el servicio); los de la 607 (65.000) y la 608 (4.999) no, **por decisión de alcance del dueño** (esta entrada) — la fuente es el instructivo y queda anotado. Nota: **el tope de la 607 cambió entre versiones** (10.000 en el instructivo "hasta abril", 65.000 en el de diciembre 2025) → la constante, si algún día se aplica, tiene que ir junto a `LayoutVersion`, que es donde ya está la versión del layout.
4. **La subida a la OFV es manual**: no hay cliente de la OFV para estos tres formatos (el cliente DGII del módulo de e-CF solo habla los web services del e-CF). Es el diseño del carril, no un hueco.

**Lo que se corrigió de este documento** (higiene, sin tocar el código): la línea `Estado` de arriba, que decía "6 abiertas (RD4, RD4b, RD6, RD7, RD2c, RD8)" cuando las seis están cerradas desde el 2026-12-10, y la fila de **RD4i**, que decía "sin commit (queda en el árbol de trabajo)" cuando sus commits existen (`5fcff0d` y `b599834`).
