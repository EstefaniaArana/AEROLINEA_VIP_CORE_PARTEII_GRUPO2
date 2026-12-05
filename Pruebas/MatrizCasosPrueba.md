# Matriz de casos de prueba · Aerolínea VIP · Segundo Parcial

Fuente: enunciado 13.3 (PU) y 13.7 (CP). Código en `Pruebas/AerolineaVIP.Pruebas`.
Resultado: **Verde** = aprobado · **Rojo** = rechazado (con causa) · completar "Obtenido" con la captura del Explorador de pruebas.

## Pruebas unitarias (PU-01 a PU-08) · `Unitarias/PruebasUnitariasReglas.cs`

| ID | Componente | Método(s) xUnit | Esperado | Obtenido |
|---|---|---|---|---|
| PU-01 | Capacidad de aeronave | PU01_VueloConSieteOcupados_RechazaOctavoPasajero, PU01_QuedaUnAsiento_NoAlcanzaParaDosPasajeros, PU01_AeronaveDeOchoAsientos_NoEsValida | Se rechaza más de 7 | Verde (3/3) |
| PU-02 | Validación de itinerario | PU02_FechaLunesConFrecuenciaDeMartes_NoEsVueloValido, PU02_FechaMartesConFrecuenciaDeMartes_EsValido | Día no autorizado rechazado (RT-02) | Verde (2/2) |
| PU-03 | Continuidad de tramos | PU03_DestinoNoCoincideConOrigenDelSiguiente_EsRechazado, PU03_ConexionGalapagosConEscala_EsContinua, PU03_ConexionMenorA30Minutos_EsRechazada | Itinerario discontinuo rechazado | Verde (3/3) |
| PU-04 | Validación de asiento | PU04_AsientoOcupadoOInexistente_NoEstaLibre, PU04_SeleccionDeAsientos_IgnoraValoresNoValidos, PU04_DosReservasMismoAsiento_SoloGanaLaPrimera | Asiento inválido u ocupado no se acepta | Verde (3/3) |
| PU-05 | Estado de reserva | PU05_TransicionesDeEstado (6 casos), PU05_ReservaPendienteVencida_NoSePuedePagar | Transición no permitida rechazada | Verde (7/7) |
| PU-06 | Estado de pago | PU06_PagoRechazado_NoSePresentaComoPagado, PU06_PagoAprobado_QuedaPagadoYSoloGuardaCuatroDigitos, PU06_MarcaQueNoCorrespondeAlNumero_EsRechazada | Rechazado no figura como pagado | Verde (3/3) |
| PU-07 | Permisos | PU07_Visitante_SoloPuedeRegistrarsePasajero, PU07_Administrador_NoPuedeAsignarRolesElevados, PU07_ControladoresAdministrativos_ExigenRolAdministrativo (6 casos) | Acción fuera del rol denegada | Verde (8/8) |
| PU-08 | Validación de datos | PU08_PasajeroSinNombres_NoEsValido, PU08_CedulaConDigitoVerificadorIncorrecto_NoEsValida, PU08_PasajeroCompleto_EsValido, PU08_PasajerosRepetidosEnLaReserva_SeDetectan, PU08_AeropuertoConCodigoIataInvalido_NoEsValido | Campos ausentes o inválidos se informan | Verde (5/5) |

## Casos funcionales e integración (CP-001 a CP-032) · `Integracion/`

| ID | Req. | Escenario | Prioridad | Método(s) xUnit | Esperado | Obtenido |
|---|---|---|---|---|---|---|
| CP-001 | RF-001 | Registro válido | Crítica | CP001_RegistroValido_CreaCuentaConRolPasajero, CP001_RegistroPublicoComoAdministrador_EsRechazadoEnElServidor | Verde | |
| CP-002 | RF-002 | Inicio de sesión válido | Crítica | CP002_InicioDeSesionValido_AccedeAlAreaAutorizada (4 roles) | Verde | |
| CP-003 | RF-002, RF-005 | Credenciales incorrectas | Crítica | CP003_ClaveIncorrecta_DeniegaSinRevelarInformacion | Verde | |
| CP-004 | RF-005 | Acceso administrativo indebido | Crítica | CP004_PasajeroEntraAFuncionAdministrativa_EsRechazado, CP004_VisitanteSinSesion_EsEnviadoAlLogin | Verde | |
| CP-005 | RF-009 | Búsqueda por origen, destino y fecha | Alta | CP005_BusquedaPorOrigenDestinoYFecha_MuestraVuelosCoincidentes | Verde | |
| CP-006 | RF-011 | Día de operación no válido | Crítica | CP006_BusquedaEnDiaSinOperacion_NoPresentaVuelos, CP006_ProgramarVueloEnDiaNoAutorizado_EsRechazado | Verde | |
| CP-007 | RF-010, RF-012 | Verificación de horarios | Alta | CP007_DetalleDelVuelo_MuestraHorarioYSentidoCorrectos | Verde | |
| CP-008 | RF-013, RF-052 | Viaje a Galápagos con escala | Crítica | CP008_ViajeAGalapagos_SeOfreceConEscalaEnGuayaquil, CP008_ItinerarioGalapagos_MuestraCuatroTramosEnOrden | Verde | |
| CP-009 | RF-017 | Límite de siete asientos | Crítica | CP009_OctavoPasajero_EsRechazado | Verde | |
| CP-010 | RF-018, RF-019 | Asignación de aeronave con conflicto | Crítica | CP010_AeronaveConConflictoHorario_NoSeAsigna | Verde | |
| CP-011 | RF-020, RF-047 | Aeronave no disponible | Crítica | CP011_AeronaveNoDisponible_NoSeAsignaAVueloNuevo | Verde | |
| CP-012 | RF-021, RF-022 | Asiento ya ocupado | Crítica | CP012_AsientoYaOcupado_SegundaAsignacionRechazada | Verde | |
| CP-013 | RF-050 | Solicitudes concurrentes | Crítica | CP013_SolicitudesSimultaneasDelMismoAsiento_SoloUnaTieneExito | Verde | |
| CP-014 | RF-024 | Datos obligatorios del pasajero | Alta | CP014_PasajeroSinNombres_InformaErrorYNoRegistra | Verde | |
| CP-015 | RF-025, RF-026 | Creación de reserva | Crítica | CP015_FlujoCompleto_RegistraReservaPendienteIdentificable | Verde | |
| CP-016 | RF-027 | Consulta de reservas propias | Alta | CP016_ConsultaDeReservas_SoloMuestraLasPropias | Verde | |
| CP-017 | RF-029, RF-030 | Compra con pago aprobado | Crítica | CP017_PagoAprobado_CompraYReservaQuedanConfirmadas | Verde | |
| CP-018 | RF-030 | Pago rechazado | Crítica | CP018_PagoRechazado_NoSePresentaComoPagado | Verde | |
| CP-019 | RF-032 | Cancelación | Alta | CP019_Cancelacion_LiberaAsientoYAnulaCompra | Verde | |
| CP-020 | RF-035, RF-036 | Check-in válido (y su constancia en Comprobantes) | Alta | CP020_CheckInDentroDeLaVentana_SeRegistra | Verde | |
| CP-021 | RF-035, RF-036 | Check-in no autorizado | Crítica | CP021_CheckInDeReservaAjena_EsDenegado, CP021_CheckInFueraDeLaVentana_EsDenegado, CP021_CheckInDeReservaNoPagada_EsDenegado | Verde | |
| CP-022 | RF-031, RF-033 | Consulta de comprobante | Alta | CP022_ConsultaDeComprobante_MuestraElDocumentoCorrectoSoloAlTitular | Verde | |
| CP-023 | RF-038, RF-039 | Asistencia desde counter | Alta | CP023_Counter_ConsultaYAtiendeReservasDeClientes | Verde | |
| CP-024 | RF-043, RF-044 | Gestión administrativa | Alta | CP024_Administrador_CreaYConsultaEntidades, CP024_Administrador_EditaUnaCuentaDeUsuario | Verde | |
| CP-025 | RF-045, RF-046 | Reporte de ocupación | Media | CP025_ReporteDeOcupacion_CoincideConLosDatos | Verde | |
| CP-026 | RF-048 | Integridad referencial | Crítica | CP026_ReservaDeVueloInexistente_EsRechazada, CP026_EliminarAeropuertoUsadoPorRutas_EsRechazado | Verde | |
| CP-027 | RF-051 | Validación en servidor | Crítica | CP027_DatosInvalidosSinValidacionDelNavegador_LosRechazaElServidor, CP027_TarjetaConLongitudIncorrecta_LaRechazaElServidor | Verde | |
| CP-028 | RF-034 | Solicitud repetida | Crítica | CP028_PagoRepetido_NoDuplicaElCobro | Verde | |
| CP-029 | RNF-009 | Diseño adaptable | Alta | CP029_PaginasPrincipales_SonAdaptables (3 páginas) + capturas | Verde | |
| CP-030 | RNF-017 | Accesibilidad básica | Media | CP030_Controles_TienenEtiquetaAsociada (3 páginas) | Verde | |
| CP-031 | RNF-013 | Restauración de respaldo | Crítica | CP031_RespaldoYRestauracion_RecuperaLosDatos | Verde | |
| CP-032 | RF-049 | Trazabilidad (auditoría) | Alta | CP032_OperacionCritica_QuedaRegistradaEnAuditoria | **Rojo**: no existe la colección de auditoría (RF-049 fuera de la primera entrega; se documenta, no se corrige) | |
