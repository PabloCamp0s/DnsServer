# fork-ci

Rama de automatización del fork (no se propone upstream). Es la rama por defecto
del fork porque GitHub solo ejecuta los workflows programados desde ella; `master`
se mantiene idéntica a la oficial.

## `Imagen oficial + fix #2266`

Cada día (y bajo demanda desde *Actions → Run workflow*):

1. Busca la última release oficial de `TechnitiumSoftware/DnsServer`.
2. Si `ghcr.io/pablocamp0s/technitium:<versión>-fix2266` ya existe, no hace nada.
3. Compila la versión oficial **sin tocar** y ejecuta `tests/Fix2266Check`:
   - **Pasa** → la versión oficial ya incluye el fix: abre una issue para volver a
     `technitium/dns-server`.
   - **Falla** → aplica los commits de `fix/dhcp-dns-update-child-zone` y de las
     ramas de `EXTRA_BRANCHES` (hoy `feature/query-logs-server-filter`: desplegable
     de servidor en Query Logs), vuelve a comprobar y publica `<versión>-fix2266`, `<versión>-fix2266-<sha>` y
     `latest-fix2266`, y abre una issue avisando.
4. Si el fix no aplica o la comprobación falla, el workflow falla y abre una issue.

`tests/Fix2266Check` comprueba el comportamiento de #2266: registros DHCP dentro de
zonas hijas, en el apex de una zona hija, y que no se escriban en la zona padre.
