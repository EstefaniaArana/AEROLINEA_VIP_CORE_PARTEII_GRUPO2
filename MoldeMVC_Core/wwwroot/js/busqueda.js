// Búsqueda de vuelos (pantallas 1 y 5): destinos dependientes del origen + validación del cliente.
// El servidor envía TODOS los destinos con el atributo data-origenes (ej. "UIO GYE"); aquí solo se
// muestran los que tienen ruta desde el origen elegido. No hay llamadas JSON. El servidor revalida (RF-051).
$(function () {
    var $form = $("#formBusqueda");
    if ($form.length === 0) return;

    var $origen = $("#origen"), $destino = $("#destino"), $fecha = $("#fecha"), $pasajeros = $("#pasajeros");
    var destinoInicial = $form.data("destino-inicial");
    var $todas = $destino.find("option[data-origenes]").clone();   // copia de todas las opciones

    function cargarDestinos() {
        var origen = $origen.val();
        var actual = $destino.val() || destinoInicial;
        $destino.find("option[data-origenes]").remove();
        $todas.each(function () {
            var origenes = ($(this).attr("data-origenes") || "").split(" ");
            if (origen && origenes.indexOf(origen) >= 0) $destino.append($(this).clone());
        });
        $destino.val($destino.find("option[value='" + actual + "']").length ? actual : "");
        destinoInicial = "";
    }

    $origen.on("change", cargarDestinos);
    cargarDestinos();

    $form.on("submit", function (e) {
        var errores = [];
        if (!$origen.val() || !$destino.val()) errores.push("Seleccione el origen y el destino.");
        if (!$fecha.val()) errores.push("Indique la fecha de salida.");
        else if ($fecha.val() < $form.data("hoy")) errores.push("La fecha no puede ser anterior a hoy.");
        var n = parseInt($pasajeros.val(), 10);
        if (isNaN(n) || n < 1 || n > 7) errores.push("La cantidad de pasajeros debe estar entre 1 y 7.");

        if (errores.length > 0) {
            e.preventDefault();
            $("#errores").html(errores.join("<br>")).show();
        }
    });

    $("#btnLimpiar").on("click", function () {
        $fecha.val(""); $pasajeros.val(1); $destino.val(""); $("#errores").hide();
    });
});
