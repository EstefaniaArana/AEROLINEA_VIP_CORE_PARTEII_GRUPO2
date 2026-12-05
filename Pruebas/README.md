# Pruebas/ · Fase 5 · Aerolínea VIP (xUnit)

Código de pruebas generado con IA (Claude) a partir de los casos del enunciado (13.3 y 13.7). Proyecto: `AerolineaVIP.Pruebas` (.NET 9, xUnit 2.9).

| Carpeta | Tipo | Casos | Necesita bases |
|---|---|---|---|
| `Unitarias/` | Unitarias conceptuales | PU-01 a PU-08 (34 ejecuciones) | No |
| `Integracion/` | Funcionales y de integración | CP-001 a CP-032 (64 en total con las unitarias) | Sí: SQL Server y MongoDB locales |

Las pruebas de integración NO tocan las bases reales:
- Copian `AerolineaVIP_MongoBD` a `AerolineaVIP_MongoBD_Pruebas` (datos e índices).
- Crean desde cero `AerolineaCore_Identity_Pruebas`; la app aplica la migración y crea roles y usuarios por código.
- Generan los vuelos de los próximos 7 días (Vuelo/Generar) y un vuelo que sale en 3 horas para probar el check-in.

## Cómo ejecutar
1. Verificar que SQL Server y MongoDB estén en ejecución y que exista `AerolineaVIP_MongoBD` (scripts de `database/`).
2. Si su SQL Server tiene instancia con nombre, editar `AerolineaVIP.Pruebas/appsettings.pruebas.json` (`Server=.\\SQLEXPRESS`).
3. Visual Studio > Prueba > **Explorador de pruebas** > Ejecutar todas.
   Por consola: `dotnet test Pruebas/AerolineaVIP.Pruebas`.
4. Para filtrar por caso: `dotnet test --filter "Caso=CP-013"`. Para las críticas: `--filter "Prioridad=Crítica"`.
5. Tomar capturas del Explorador de pruebas (verde/rojo) para el informe.

## Resultado esperado
- Unitarias: 34/34 en verde (ya ejecutadas por el equipo con el código de Models).
- CP-032 (trazabilidad, RF-049) queda en **rojo**: la auditoría no se implementó en la primera entrega. Según las instrucciones (5.3) se documenta y no se corrige en esta entrega.
- CP-029 y CP-030 revisan el HTML generado. La revisión visual en escritorio, tablet y móvil se respalda con capturas (F12 > modo dispositivo).
- CP-031 simula respaldo y restauración con el driver (equivalente a `mongodump`/`mongorestore`).
