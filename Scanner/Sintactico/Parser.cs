using System;
using System.Collections.Generic;
using System.Linq;
using NanoRBCompiler.Scanner;
using NanoRBCompiler.Semantico;

namespace NanoRBCompiler.Sintactico
{
    public class ErrorSintactico
    {
        public int Linea { get; }
        public string Mensaje { get; }

        public ErrorSintactico(int linea, string mensaje)
        {
            Linea = linea;
            Mensaje = mensaje;
        }

        public override string ToString() => $"[Línea {Linea,2}] Error Sintáctico: {Mensaje}";
    }

    /// <summary>
    /// Fase 2: analizador sintáctico descendente recursivo (LL(1)) para la gramática de NanoRB.
    /// Construye el AST con las clases de AnalizadorSemantico.cs.
    ///
    /// Equivalencias con la gramática del cuadernillo:
    ///   EXPRESION / EXPRESION_PRIMA y TERMINO / TERMINO_PRIMA se implementan con un ciclo (while),
    ///   que es la forma iterativa de la recursión por la derecha y da asociatividad izquierda.
    ///   INSTRUCCIONES / INSTRUCCIONES_PRIMA y LISTA_SALIDA / LISTA_SALIDA_PRIMA igual.
    ///
    /// Recuperación de errores: MODO PÁNICO. Al detectar un error se descartan tokens hasta el
    /// siguiente SALTO (fin de línea) y se continúa, para reportar varios errores en una pasada.
    /// </summary>
    public class Parser
    {
        // Códigos de token (tabla de la Fase 1)
        private const int EOF = 0;
        private const int ID = 100, ENTERO = 101, REAL = 102, CADENA = 103;
        private const int ASIGNA = 104, IGUAL = 105, DIFERENTE = 106, MENOR = 107, MENOR_IGUAL = 108, MAYOR = 109, MAYOR_IGUAL = 110;
        private const int MAS = 111, MENOS = 112, POR = 113, ENTRE = 114;
        private const int PAR_ABRE = 115, PAR_CIERRA = 116, COMA = 117, SALTO = 118;
        private const int START = 200, FINISH = 201, WHOLE = 202, DEC = 203, IF = 204, ELSIF = 205,
                          ELSE = 206, END = 207, WHILE = 208, GETS = 209, PUTS = 210;

        private sealed class ErrorSintacticoException : Exception { }

        private readonly List<Token> _tokens;
        private int _pos = 0;
        private readonly List<ErrorSintactico> _errores = new();
        private bool _endFaltante = false;   // anti-cascada: ya se reportó que falta un 'end'

        public IReadOnlyList<ErrorSintactico> Errores => _errores;
        public bool TieneErrores => _errores.Count > 0;

        public Parser(IEnumerable<Token> tokens)
        {
            _tokens = tokens.Where(t => t.Codigo != EOF).ToList();
            int ultimaLinea = _tokens.Count > 0 ? _tokens[^1].Linea : 1;
            _tokens.Add(new Token(EOF, "fin de archivo", ultimaLinea, 0)); // centinela
        }

        // ------------------------------------------------------------------
        //  Interfaz del parser (Fase 2, Ejercicio 7)
        // ------------------------------------------------------------------
        private Token Actual => _tokens[_pos];
        private int VerToken() => _tokens[_pos].Codigo;

        private Token Avanzar()
        {
            var t = _tokens[_pos];
            if (t.Codigo != EOF) _pos++;
            return t;
        }

        private static string Describir(Token t)
        {
            return t.Codigo switch
            {
                EOF => "el fin del archivo",
                SALTO => "un salto de línea",
                _ => $"'{t.Lexema}'"
            };
        }

        private void RegistrarError(string mensaje)
        {
            _errores.Add(new ErrorSintactico(Actual.Linea, mensaje));
        }

        private ErrorSintacticoException Error(string mensaje)
        {
            RegistrarError(mensaje);
            return new ErrorSintacticoException();
        }

        private Token Consumir(int codigo, string descripcion)
        {
            if (VerToken() == codigo) return Avanzar();
            throw Error($"se esperaba {descripcion}, pero se encontró {Describir(Actual)}.");
        }

        /// <summary>Modo pánico: descarta hasta el final de la línea (consume el SALTO). No consume 'finish'.</summary>
        private void Sincronizar()
        {
            while (VerToken() != SALTO && VerToken() != EOF && VerToken() != FINISH)
                Avanzar();
            if (VerToken() == SALTO) Avanzar();
        }

        // ------------------------------------------------------------------
        //  1. PROGRAMA -> start SALTO INSTRUCCIONES finish
        //     (se toleran líneas en blanco / comentarios antes de 'start' y después de 'finish')
        // ------------------------------------------------------------------
        public NodoPrograma? Analizar()
        {
            var programa = new NodoPrograma();

            SaltarSaltos();
            programa.Linea = Actual.Linea;

            if (VerToken() == START) Avanzar();
            else RegistrarError($"el programa debe comenzar con 'start', pero se encontró {Describir(Actual)}.");

            if (VerToken() == SALTO) Avanzar();
            else RegistrarError($"se esperaba un salto de línea después de 'start', pero se encontró {Describir(Actual)}.");

            programa.Instrucciones.AddRange(Instrucciones(FINISH));

            if (VerToken() == FINISH) Avanzar();
            else RegistrarError("falta 'finish' al final del programa.");

            SaltarSaltos();
            if (VerToken() != EOF)
                RegistrarError($"no puede haber código después de 'finish' (se encontró {Describir(Actual)}).");

            return TieneErrores ? null : programa;
        }

        private void SaltarSaltos()
        {
            while (VerToken() == SALTO) Avanzar();
        }

        // ------------------------------------------------------------------
        //  2-6. INSTRUCCIONES / LINEA: lista de líneas hasta un token de cierre
        // ------------------------------------------------------------------
        private List<NodoAST> Instrucciones(params int[] cierres)
        {
            var lista = new List<NodoAST>();

            while (VerToken() != EOF && !cierres.Contains(VerToken()))
            {
                if (VerToken() == SALTO) { Avanzar(); continue; }  // LINEA -> SALTO (línea vacía o de comentario)

                try
                {
                    lista.Add(Instruccion());                       // LINEA -> INSTRUCCION SALTO
                    if (_endFaltante) _endFaltante = false;         // ya se reportó la falta de 'end': no se reporta otro error
                    else Consumir(SALTO, "un salto de línea al terminar la instrucción");
                }
                catch (ErrorSintacticoException)
                {
                    Sincronizar();
                }
            }
            return lista;
        }

        private static readonly int[] CierresBloque = { END, ELSIF, ELSE, FINISH };

        // 7. INSTRUCCION -> DECLARACION | ASIGNACION | ESTRUCTURA_IF | CICLO_WHILE | ENTRADA_SALIDA
        private NodoAST Instruccion()
        {
            switch (VerToken())
            {
                case WHOLE:
                case DEC:
                    return Declaracion();
                case ID:
                    return Asignacion();
                case IF:
                    return EstructuraIf();
                case WHILE:
                    return CicloWhile();
                case PUTS:
                    return Salida();
                case GETS:
                    return Entrada();
                default:
                    throw Error($"se esperaba una instrucción (whole, dec, if, while, puts, gets o un identificador), pero se encontró {Describir(Actual)}.");
            }
        }

        // 12-14. DECLARACION -> TIPO_DATO id
        private NodoAST Declaracion()
        {
            var tipoToken = Avanzar();
            var tipo = tipoToken.Codigo == WHOLE ? TipoDato.Whole : TipoDato.Dec;
            var id = Consumir(ID, $"el nombre de la variable después de '{tipoToken.Lexema}'");
            return new NodoDeclaracion(tipo, id.Lexema, tipoToken.Linea);
        }

        // 15. ASIGNACION -> id "=" EXPRESION
        private NodoAST Asignacion()
        {
            var id = Avanzar();
            Consumir(ASIGNA, $"'=' después de '{id.Lexema}'");
            var expr = Expresion();
            return new NodoAsignacion(id.Lexema, expr, id.Linea);
        }

        // 37. "gets" id
        private NodoAST Entrada()
        {
            var tok = Avanzar();
            var id = Consumir(ID, "el nombre de una variable después de 'gets'");
            return new NodoEntradaSalida("gets", new List<NodoAST> { new NodoIdentificador(id.Lexema, id.Linea) }, tok.Linea);
        }

        // 36, 38-40. "puts" LISTA_SALIDA   (EXPRESION { "," EXPRESION })
        private NodoAST Salida()
        {
            var tok = Avanzar();
            var elementos = new List<NodoAST> { Expresion() };
            while (VerToken() == COMA)
            {
                Avanzar();
                elementos.Add(Expresion());
            }
            return new NodoEntradaSalida("puts", elementos, tok.Linea);
        }

        // 29-32. if CONDICION SALTO INSTRUCCIONES { elsif ... } [ else ... ] end
        private NodoAST EstructuraIf()
        {
            var nodo = CadenaIf();
            CerrarConEnd("if");
            return nodo;
        }

        // Parte "if/elsif" sin consumir 'end' (el 'end' lo consume solo la estructura completa).
        private NodoEstructuraControl CadenaIf()
        {
            var tok = Avanzar(); // 'if' o 'elsif'
            var cond = CabeceraCondicion();
            var cuerpo = Instrucciones(CierresBloque);

            NodoAST? alternativa = null;
            if (VerToken() == ELSIF)
            {
                alternativa = CadenaIf();
            }
            else if (VerToken() == ELSE)
            {
                var tokElse = Avanzar();
                if (VerToken() == SALTO) Avanzar();
                else RegistrarError($"se esperaba un salto de línea después de 'else', pero se encontró {Describir(Actual)}.");

                var bloqueElse = new NodoPrograma { Linea = tokElse.Linea };
                bloqueElse.Instrucciones.AddRange(Instrucciones(END, FINISH));
                alternativa = bloqueElse;
            }

            return new NodoEstructuraControl("if", cond, cuerpo, tok.Linea, alternativa);
        }

        // 35. while CONDICION SALTO INSTRUCCIONES end
        private NodoAST CicloWhile()
        {
            var tok = Avanzar();
            var cond = CabeceraCondicion();
            var cuerpo = Instrucciones(CierresBloque);
            CerrarConEnd("while");
            return new NodoEstructuraControl("while", cond, cuerpo, tok.Linea);
        }

        // CONDICION SALTO. Si la cabecera tiene un error, se recupera en esa línea y el cuerpo se sigue analizando.
        private NodoAST CabeceraCondicion()
        {
            try
            {
                var cond = Condicion();
                Consumir(SALTO, "un salto de línea después de la condición");
                return cond;
            }
            catch (ErrorSintacticoException)
            {
                Sincronizar();
                int l = Actual.Linea;
                return new NodoCondicion("==", new NodoLiteral("0", TipoDato.Whole, l), new NodoLiteral("0", TipoDato.Whole, l), l);
            }
        }

        // Falta de 'end': se reporta y NO se consume nada (inserción virtual del token).
        private void CerrarConEnd(string estructura)
        {
            if (VerToken() == END) Avanzar();
            else
            {
                RegistrarError($"falta 'end' para cerrar el '{estructura}'; se encontró {Describir(Actual)}.");
                _endFaltante = true;
            }
        }

        // 33-34. CONDICION -> EXPRESION OPERADOR_RELACIONAL EXPRESION
        private NodoAST Condicion()
        {
            int linea = Actual.Linea;
            var izq = Expresion();

            if (!EsOperadorRelacional(VerToken()))
            {
                string pista = VerToken() == ASIGNA ? " (¿quisiste usar '==' para comparar?)" : "";
                throw Error($"se esperaba un operador relacional (==, !=, <, <=, >, >=), pero se encontró {Describir(Actual)}.{pista}");
            }

            var op = Avanzar();
            var der = Expresion();
            return new NodoCondicion(op.Lexema, izq, der, linea);
        }

        private static bool EsOperadorRelacional(int codigo) => codigo >= IGUAL && codigo <= MAYOR_IGUAL;

        // 16-18. EXPRESION -> TERMINO { (+|-) TERMINO }     (asociatividad izquierda)
        private NodoAST Expresion()
        {
            var izq = Termino();
            while (VerToken() == MAS || VerToken() == MENOS)
            {
                var op = Avanzar();
                var der = Termino();
                izq = new NodoOperacionBinaria(op.Lexema, izq, der, op.Linea);
            }
            return izq;
        }

        // 19-21. TERMINO -> FACTOR { (*|/) FACTOR }
        private NodoAST Termino()
        {
            var izq = Factor();
            while (VerToken() == POR || VerToken() == ENTRE)
            {
                var op = Avanzar();
                var der = Factor();
                izq = new NodoOperacionBinaria(op.Lexema, izq, der, op.Linea);
            }
            return izq;
        }

        // 22-26. FACTOR -> id | num_entero | num_real | cadena | "(" EXPRESION ")"
        private NodoAST Factor()
        {
            var t = Actual;
            switch (t.Codigo)
            {
                case ID:
                    Avanzar();
                    return new NodoIdentificador(t.Lexema, t.Linea);
                case ENTERO:
                    Avanzar();
                    return new NodoLiteral(t.Lexema, TipoDato.Whole, t.Linea);
                case REAL:
                    Avanzar();
                    return new NodoLiteral(t.Lexema, TipoDato.Dec, t.Linea);
                case CADENA:
                    Avanzar();
                    return new NodoLiteral(t.Lexema, TipoDato.Cadena, t.Linea);
                case PAR_ABRE:
                {
                    Avanzar();
                    var e = Expresion();
                    Consumir(PAR_CIERRA, "')' para cerrar el paréntesis");
                    return e;
                }
                default:
                    throw Error($"se esperaba un identificador, un número, una cadena o '(', pero se encontró {Describir(Actual)}.");
            }
        }

        public void ImprimirErrores()
        {
            Console.WriteLine("================ REPORTE DE ERRORES SINTÁCTICOS ================");
            if (_errores.Count == 0) Console.WriteLine("Análisis sintáctico completado sin errores.");
            foreach (var e in _errores) Console.WriteLine(e);
            if (_errores.Count > 0) Console.WriteLine($"\nTotal de errores sintácticos detectados: {_errores.Count}");
        }
    }
}
