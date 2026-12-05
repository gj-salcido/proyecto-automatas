using System;
using System.Collections.Generic;
using NanoRBCompiler.Semantico;
using NanoRBCompiler.TablaSimbolos;

namespace NanoRBCompiler.Cuadruplos
{
    /// <summary>
    /// Fase 4: recorre el AST (ya comprobado por el analizador semántico) y produce cuádruplos.
    /// No optimiza: cada operación produce su temporal y cada asignación copia el temporal a la variable.
    ///
    /// Convenciones (las mismas que usa la Fase 6):
    ///   temporales  t1, t2, ...           etiquetas  L1, L2, ...
    ///   variables   con su nombre fuente  (el ensamblador las traduce a v_&lt;id&gt;)
    ///   campo vacío "_"
    /// </summary>
    public class GeneradorCuadruplos
    {
        private readonly TablaSimbolosManager _tabla;
        private readonly List<Cuadruplo> _cuadruplos = new();
        private readonly List<Temporal> _temporales = new();
        private int _contadorTemporales = 0;
        private int _contadorEtiquetas = 0;

        public GeneradorCuadruplos(TablaSimbolosManager tabla)
        {
            _tabla = tabla;
        }

        public ResultadoCuadruplos Generar(NodoPrograma programa)
        {
            foreach (var instruccion in programa.Instrucciones)
                GenerarInstruccion(instruccion);

            return new ResultadoCuadruplos(_cuadruplos, _temporales);
        }

        // ------------------------------------------------------------------
        //  Utilidades
        // ------------------------------------------------------------------
        private void Emitir(string op, string arg1, string arg2, string resultado, int linea)
        {
            _cuadruplos.Add(new Cuadruplo(op, arg1, arg2, resultado, linea));
        }

        private string NuevoTemporal(TipoDato tipo)
        {
            _contadorTemporales++;
            string nombre = $"t{_contadorTemporales}";
            // El cuádruplo que lo define es el que se emite justo después de pedirlo.
            _temporales.Add(new Temporal(nombre, tipo, _cuadruplos.Count + 1));
            return nombre;
        }

        private string NuevaEtiqueta()
        {
            _contadorEtiquetas++;
            return $"L{_contadorEtiquetas}";
        }

        private static TipoDato TipoDe(NodoAST nodo)
        {
            if (nodo is NodoLiteral lit) return lit.TipoLiteral;
            return nodo.TipoResultado;
        }

        private TipoDato TipoVariable(string nombre)
        {
            if (_tabla.TryObtener(nombre, out var simbolo) && simbolo != null && simbolo.EsVariableNumerica)
                return simbolo.Tipo;
            throw new InvalidOperationException($"La variable '{nombre}' no está declarada: no se debe generar código con errores semánticos.");
        }

        /// <summary>Promoción whole -> dec: (int2real, lugar, _, tN).</summary>
        private string Promover(string lugar, int linea)
        {
            string t = NuevoTemporal(TipoDato.Dec);
            Emitir(Op.IntAReal, lugar, Cuadruplo.Vacio, t, linea);
            return t;
        }

        // ------------------------------------------------------------------
        //  Instrucciones
        // ------------------------------------------------------------------
        private void GenerarInstruccion(NodoAST nodo)
        {
            switch (nodo)
            {
                case NodoPrograma bloque:
                    foreach (var inst in bloque.Instrucciones) GenerarInstruccion(inst);
                    break;

                case NodoDeclaracion:
                    break; // una declaración no genera código: solo reserva espacio en .DATA

                case NodoAsignacion asig:
                    GenerarAsignacion(asig);
                    break;

                case NodoEntradaSalida es:
                    GenerarEntradaSalida(es);
                    break;

                case NodoEstructuraControl ctrl when ctrl.TipoEstructura == "while":
                    GenerarWhile(ctrl);
                    break;

                case NodoEstructuraControl ctrl:
                    GenerarIf(ctrl, null);
                    break;

                default:
                    throw new InvalidOperationException($"Nodo no soportado por el generador de cuádruplos: {nodo.GetType().Name}");
            }
        }

        private void GenerarAsignacion(NodoAsignacion asig)
        {
            string lugar = GenerarExpresion(asig.Expresion);

            // dec = whole: se promueve el valor antes de guardarlo
            if (TipoVariable(asig.Variable) == TipoDato.Dec && TipoDe(asig.Expresion) == TipoDato.Whole)
                lugar = Promover(lugar, asig.Linea);

            Emitir(Op.Asigna, lugar, Cuadruplo.Vacio, asig.Variable, asig.Linea);
        }

        private void GenerarEntradaSalida(NodoEntradaSalida es)
        {
            if (es.Instruccion == "gets")
            {
                foreach (var elem in es.Elementos)
                {
                    var id = (NodoIdentificador)elem;
                    Emitir(Op.Read, Cuadruplo.Vacio, Cuadruplo.Vacio, id.Nombre, es.Linea);
                }
                return;
            }

            // puts: un print por elemento y un println al final de la lista
            foreach (var elem in es.Elementos)
            {
                if (elem is NodoLiteral lit && lit.TipoLiteral == TipoDato.Cadena)
                {
                    Emitir(Op.Print, lit.Valor, Cuadruplo.Vacio, Cuadruplo.Vacio, es.Linea); // la cadena conserva sus comillas
                }
                else
                {
                    string lugar = GenerarExpresion(elem);
                    Emitir(Op.Print, lugar, Cuadruplo.Vacio, Cuadruplo.Vacio, es.Linea);
                }
            }
            Emitir(Op.PrintNl, Cuadruplo.Vacio, Cuadruplo.Vacio, Cuadruplo.Vacio, es.Linea);
        }

        // while:  L_ini: cond; if_false t, L_fin; cuerpo; goto L_ini; L_fin:
        private void GenerarWhile(NodoEstructuraControl ciclo)
        {
            string etiquetaInicio = NuevaEtiqueta();
            string etiquetaFin = NuevaEtiqueta();

            Emitir(Op.Label, etiquetaInicio, Cuadruplo.Vacio, Cuadruplo.Vacio, ciclo.Linea);
            string cond = GenerarCondicion((NodoCondicion)ciclo.Condicion);
            Emitir(Op.IfFalse, cond, Cuadruplo.Vacio, etiquetaFin, ciclo.Linea);

            foreach (var inst in ciclo.Cuerpo) GenerarInstruccion(inst);

            Emitir(Op.Goto, Cuadruplo.Vacio, Cuadruplo.Vacio, etiquetaInicio, ciclo.Linea);
            Emitir(Op.Label, etiquetaFin, Cuadruplo.Vacio, Cuadruplo.Vacio, ciclo.Linea);
        }

        // if / elsif / else.  Toda la cadena comparte UNA etiqueta de fin.
        //   cond; if_false t, L_sig; cuerpo; goto L_fin; L_sig: (elsif o else) ...; L_fin:
        private void GenerarIf(NodoEstructuraControl nodoIf, string? etiquetaFin)
        {
            bool esRaiz = etiquetaFin == null;
            if (esRaiz && nodoIf.Alternativa != null) etiquetaFin = NuevaEtiqueta();

            string cond = GenerarCondicion((NodoCondicion)nodoIf.Condicion);
            string etiquetaSiguiente = NuevaEtiqueta();
            Emitir(Op.IfFalse, cond, Cuadruplo.Vacio, etiquetaSiguiente, nodoIf.Linea);

            foreach (var inst in nodoIf.Cuerpo) GenerarInstruccion(inst);

            if (nodoIf.Alternativa == null)
            {
                Emitir(Op.Label, etiquetaSiguiente, Cuadruplo.Vacio, Cuadruplo.Vacio, nodoIf.Linea);
            }
            else
            {
                Emitir(Op.Goto, Cuadruplo.Vacio, Cuadruplo.Vacio, etiquetaFin!, nodoIf.Linea);
                Emitir(Op.Label, etiquetaSiguiente, Cuadruplo.Vacio, Cuadruplo.Vacio, nodoIf.Linea);

                if (nodoIf.Alternativa is NodoEstructuraControl elsif)
                    GenerarIf(elsif, etiquetaFin);          // elsif: se encadena con la misma etiqueta de fin
                else
                    GenerarInstruccion(nodoIf.Alternativa); // else: bloque de instrucciones
            }

            if (esRaiz && etiquetaFin != null)
                Emitir(Op.Label, etiquetaFin, Cuadruplo.Vacio, Cuadruplo.Vacio, nodoIf.Linea);
        }

        // ------------------------------------------------------------------
        //  Expresiones: devuelven el "lugar" donde queda el valor (variable, literal o temporal)
        // ------------------------------------------------------------------
        private string GenerarExpresion(NodoAST nodo)
        {
            switch (nodo)
            {
                case NodoLiteral lit:
                    return lit.Valor;

                case NodoIdentificador id:
                    return id.Nombre;

                case NodoOperacionBinaria op:
                {
                    string izq = GenerarExpresion(op.Izquierdo);
                    string der = GenerarExpresion(op.Derecho);

                    if (op.TipoResultado == TipoDato.Dec)
                    {
                        if (TipoDe(op.Izquierdo) == TipoDato.Whole) izq = Promover(izq, op.Linea);
                        if (TipoDe(op.Derecho) == TipoDato.Whole) der = Promover(der, op.Linea);
                    }

                    string t = NuevoTemporal(op.TipoResultado);
                    Emitir(op.Operador, izq, der, t, op.Linea);
                    return t;
                }

                default:
                    throw new InvalidOperationException($"Expresión no soportada por el generador de cuádruplos: {nodo.GetType().Name}");
            }
        }

        // Condición: (op_rel, a, b, tN). El resultado es un temporal whole (0 o 1).
        private string GenerarCondicion(NodoCondicion cond)
        {
            string izq = GenerarExpresion(cond.Izquierdo);
            string der = GenerarExpresion(cond.Derecho);

            TipoDato ti = TipoDe(cond.Izquierdo);
            TipoDato td = TipoDe(cond.Derecho);
            if (ti != td) // whole contra dec: se promueve el whole
            {
                if (ti == TipoDato.Whole) izq = Promover(izq, cond.Linea);
                if (td == TipoDato.Whole) der = Promover(der, cond.Linea);
            }

            string t = NuevoTemporal(TipoDato.Whole);
            string operador = cond.OperadorRelacional switch
            {
                "==" => Op.Igual,
                "!=" => Op.Distinto,
                _ => cond.OperadorRelacional
            };
            Emitir(operador, izq, der, t, cond.Linea);
            return t;
        }
    }
}
