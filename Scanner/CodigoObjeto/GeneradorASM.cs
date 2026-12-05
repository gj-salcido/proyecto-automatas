using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NanoRBCompiler.Cuadruplos;
using NanoRBCompiler.Semantico;
using NanoRBCompiler.TablaSimbolos;

namespace NanoRBCompiler.CodigoObjeto
{
    public class ResultadoASM
    {
        public string Codigo { get; init; } = "";
        public int InstruccionesDeCuadruplos { get; init; }
        public int InstruccionesPrologoEpilogo { get; init; }
        public int AccesosAMemoria { get; init; }
        public int Temporales { get; init; }
        public int Cadenas { get; init; }
        public int BytesData { get; init; }

        public int InstruccionesTotales => InstruccionesDeCuadruplos + InstruccionesPrologoEpilogo;

        public string Metricas()
        {
            var sb = new StringBuilder();
            sb.AppendLine("================ MÉTRICAS DEL CÓDIGO OBJETO (sin biblioteca) ================");
            sb.AppendLine($"Instrucciones generadas        : {InstruccionesTotales}  ({InstruccionesDeCuadruplos} de los cuádruplos + {InstruccionesPrologoEpilogo} de prólogo/epílogo)");
            sb.AppendLine($"Instrucciones con acceso a mem.: {AccesosAMemoria}");
            sb.AppendLine($"Temporales en memoria          : {Temporales}");
            sb.AppendLine($"Cadenas (msgN)                 : {Cadenas}");
            sb.AppendLine($"Tamaño de .DATA                : {BytesData} bytes");
            return sb.ToString();
        }
    }

    /// <summary>
    /// Fase 6: traduce los cuádruplos a ensamblador 8086 para EMU8086 usando las plantillas del
    /// cuadernillo (Ejercicio 3). Representación: whole = 16 bits con signo; dec = punto fijo x10.
    /// </summary>
    public class GeneradorASM
    {
        private static readonly Regex RxTemporal = new(@"^t\d+$", RegexOptions.Compiled);
        private static readonly Regex RxAccesoMemoria = new(@"\b(v_[A-Za-z0-9_]+|t\d+)\b", RegexOptions.Compiled);

        private readonly TablaSimbolosManager _tabla;
        private readonly IReadOnlyList<Cuadruplo> _cuadruplos;
        private readonly Dictionary<string, Temporal> _temporales;

        private readonly List<string> _mensajes = new();                 // msg1..msgN (texto sin comillas)
        private readonly Dictionary<string, int> _indiceMensaje = new();

        private readonly StringBuilder _cuerpo = new();
        private int _instrucciones, _instruccionesPrologo, _accesosMemoria;
        private bool _enPrologo;
        private int _k = 0;   // numerador compartido para cierto_k / finc_k / sigue_k

        public GeneradorASM(TablaSimbolosManager tabla, ResultadoCuadruplos cuadruplos)
        {
            _tabla = tabla;
            _cuadruplos = cuadruplos.Cuadruplos;
            _temporales = cuadruplos.Temporales.ToDictionary(t => t.Nombre);
        }

        // ------------------------------------------------------------------
        //  Punto de entrada
        // ------------------------------------------------------------------
        public ResultadoASM Generar(string nombrePrograma = "programa")
        {
            _tabla.AsignarOffsets();
            RecolectarMensajes();

            // ---- prólogo ----
            _enPrologo = true;
            Comentario("Prologo: inicializa el segmento de datos");
            I("mov ax, @data");
            I("mov ds, ax");
            _enPrologo = false;

            // ---- cuerpo ----
            for (int n = 0; n < _cuadruplos.Count; n++)
            {
                var q = _cuadruplos[n];
                _cuerpo.AppendLine($"    ; ({n + 1}) {q}");
                GenerarCuadruplo(q);
            }

            // ---- epílogo ----
            _enPrologo = true;
            Comentario("Epilogo: regresa al sistema operativo");
            I("mov ax, 4C00h");
            I("int 21h");
            _enPrologo = false;

            string data = ConstruirData(out int bytesData);

            var sb = new StringBuilder();
            sb.AppendLine($"; ============================================================================");
            sb.AppendLine($";  NanoRB -> 8086 (EMU8086)       programa: {nombrePrograma}");
            sb.AppendLine($";  whole = entero de 16 bits con signo | dec = punto fijo, valor x10 (3.5 -> 35)");
            sb.AppendLine($"; ============================================================================");
            sb.AppendLine(".model small");
            sb.AppendLine(".stack 100h");
            sb.AppendLine();
            sb.Append(data);
            sb.AppendLine();
            sb.AppendLine(".code");
            sb.AppendLine("main proc");
            sb.Append(_cuerpo);
            sb.AppendLine("main endp");
            sb.Append(BibliotecaES.Codigo);
            sb.AppendLine();
            sb.AppendLine("end main");

            return new ResultadoASM
            {
                Codigo = sb.ToString(),
                InstruccionesDeCuadruplos = _instrucciones,
                InstruccionesPrologoEpilogo = _instruccionesPrologo,
                AccesosAMemoria = _accesosMemoria,
                Temporales = _temporales.Count,
                Cadenas = _mensajes.Count,
                BytesData = bytesData
            };
        }

        // ------------------------------------------------------------------
        //  Sección .data
        // ------------------------------------------------------------------
        private string ConstruirData(out int bytes)
        {
            var sb = new StringBuilder();
            sb.AppendLine(".data");
            sb.AppendLine("    ; --- variables de usuario (orden de declaracion) ---");
            int offset = 0;
            foreach (var s in _tabla.Simbolos.Where(x => x.EsVariableNumerica).OrderBy(x => x.OrdenDeclaracion))
            {
                string tipo = s.Tipo == TipoDato.Dec ? "dec" : "whole";
                sb.AppendLine($"    {s.NombreAsm,-14} dw 0          ; {s.OffsetMemoria:X4}h  {tipo} {s.Lexema}");
                offset += 2;
            }

            if (_temporales.Count > 0)
            {
                sb.AppendLine("    ; --- temporales del compilador ---");
                foreach (var t in _temporales.Values)
                {
                    string tipo = t.Tipo == TipoDato.Dec ? "dec" : "whole";
                    sb.AppendLine($"    {t.Nombre,-14} dw 0          ; {offset:X4}h  {tipo}");
                    offset += 2;
                }
            }

            if (_mensajes.Count > 0)
            {
                sb.AppendLine("    ; --- cadenas de puts (terminadas en 0) ---");
                for (int i = 0; i < _mensajes.Count; i++)
                {
                    sb.AppendLine($"    msg{i + 1,-11} db {CadenaADb(_mensajes[i])}");
                    offset += CuentaBytes(_mensajes[i]) + 1;
                }
            }

            // mensajes de error que usan READ_INT y READ_REAL (la biblioteca siempre se incluye)
            sb.AppendLine("    ; --- mensajes de validacion de entrada ---");
            const string errorEntero = "Error: ingrese un entero entre -32768 y 32767";
            const string errorReal = "Error: ingrese un real con punto, entre -3276.8 y 3276.7";
            sb.AppendLine($"    {"err_int",-14} db {CadenaADb(errorEntero)}");
            sb.AppendLine($"    {"err_real",-14} db {CadenaADb(errorReal)}");
            offset += CuentaBytes(errorEntero) + 1 + CuentaBytes(errorReal) + 1;

            bytes = offset;
            return sb.ToString();
        }

        private void RecolectarMensajes()
        {
            foreach (var q in _cuadruplos.Where(c => c.Operador == Op.Print && EsCadena(c.Arg1)))
            {
                string texto = QuitarComillas(q.Arg1);
                if (!_indiceMensaje.ContainsKey(texto))
                {
                    _mensajes.Add(texto);
                    _indiceMensaje[texto] = _mensajes.Count;
                }
            }
        }

        // 'abc' para caracteres normales; los especiales (', $, no ASCII) van como bytes numericos (CP437).
        private static string CadenaADb(string texto)
        {
            var partes = new List<string>();
            var actual = new StringBuilder();

            foreach (char c in texto)
            {
                int b = ByteCp437(c);
                bool normal = b >= 32 && b < 127 && c != '\'' && c != '$';
                if (normal)
                {
                    actual.Append((char)b);
                }
                else
                {
                    if (actual.Length > 0) { partes.Add($"'{actual}'"); actual.Clear(); }
                    string hex = b.ToString("X");
                    if (!char.IsDigit(hex[0])) hex = "0" + hex;   // en MASM/EMU8086 un hexadecimal debe empezar con digito
                    partes.Add(hex + "h");
                }
            }
            if (actual.Length > 0) partes.Add($"'{actual}'");
            partes.Add("0");
            return string.Join(", ", partes);
        }

        private static int CuentaBytes(string texto) => texto.Length;

        private static int ByteCp437(char c)
        {
            return c switch
            {
                'á' => 0xA0, 'é' => 0x82, 'í' => 0xA1, 'ó' => 0xA2, 'ú' => 0xA3,
                'ñ' => 0xA4, 'Ñ' => 0xA5, 'ü' => 0x81, '¿' => 0xA8, '¡' => 0xAD,
                'Á' => 0x41, 'É' => 0x45, 'Í' => 0x49, 'Ó' => 0x4F, 'Ú' => 0x55,
                _ when c < 128 => c,
                _ => '?'
            };
        }

        // ------------------------------------------------------------------
        //  Emisión de líneas
        // ------------------------------------------------------------------
        private void I(string instruccion)
        {
            _cuerpo.AppendLine($"    {instruccion}");
            if (_enPrologo) _instruccionesPrologo++; else _instrucciones++;

            // ¿accede a memoria? (variable, temporal) -- 'offset msgN' no cuenta
            if (RxAccesoMemoria.IsMatch(instruccion)) _accesosMemoria++;
        }

        private void Etiqueta(string nombre) => _cuerpo.AppendLine($"{nombre}:");
        private void Comentario(string texto) => _cuerpo.AppendLine($"    ; {texto}");

        // ------------------------------------------------------------------
        //  Operandos
        // ------------------------------------------------------------------
        private static bool EsLiteral(string s) => s.Length > 0 && char.IsDigit(s[0]);
        private static bool EsLiteralReal(string s) => EsLiteral(s) && s.Contains('.');
        private static bool EsCadena(string s) => s.Length >= 2 && s[0] == '"';
        private static string QuitarComillas(string s) => s.Substring(1, s.Length - 2);
        private static bool EsTemporal(string s) => RxTemporal.IsMatch(s);

        private TipoDato TipoDe(string lugar)
        {
            if (EsLiteral(lugar)) return EsLiteralReal(lugar) ? TipoDato.Dec : TipoDato.Whole;
            if (EsTemporal(lugar)) return _temporales[lugar].Tipo;
            if (_tabla.TryObtener(lugar, out var s) && s != null) return s.Tipo;
            throw new InvalidOperationException($"Operando desconocido en los cuádruplos: '{lugar}'");
        }

        private string Memoria(string lugar)
        {
            if (EsTemporal(lugar)) return lugar;
            if (_tabla.TryObtener(lugar, out var s) && s != null && s.NombreAsm.Length > 0) return s.NombreAsm;
            throw new InvalidOperationException($"La variable '{lugar}' no tiene nombre en ensamblador.");
        }

        /// <summary>Valor inmediato de un literal. Los reales se guardan x10; un entero se escala si el contexto es dec.</summary>
        private static string Inmediato(string literal, bool contextoDec)
        {
            decimal v = decimal.Parse(literal, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
            if (EsLiteralReal(literal) || contextoDec) v *= 10m;
            return ((int)decimal.Truncate(v)).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Operando listo para ensamblar: inmediato, variable v_x o temporal tN.</summary>
        private string Operando(string lugar, bool contextoDec)
        {
            return EsLiteral(lugar) ? Inmediato(lugar, contextoDec) : Memoria(lugar);
        }

        // ------------------------------------------------------------------
        //  Plantillas por cuádruplo (Fase 6, Ejercicio 3)
        // ------------------------------------------------------------------
        private void GenerarCuadruplo(Cuadruplo q)
        {
            switch (q.Operador)
            {
                case Op.Asigna: Asignacion(q); break;
                case Op.IntAReal: IntAReal(q); break;
                case Op.Suma: Aditiva(q, "add"); break;
                case Op.Resta: Aditiva(q, "sub"); break;
                case Op.Mult: Multiplicacion(q); break;
                case Op.Div: Division(q); break;
                case "<": case "<=": case ">": case ">=": case Op.Igual: case Op.Distinto:
                    Relacional(q); break;
                case Op.IfFalse: IfFalse(q); break;
                case Op.Goto: I($"jmp {q.Resultado}"); break;
                case Op.Label: Etiqueta(q.Arg1); break;
                case Op.Read: Lectura(q); break;
                case Op.Print: Impresion(q); break;
                case Op.PrintNl: I("call PRINT_NL"); break;
                default:
                    throw new InvalidOperationException($"Operador de cuádruplo desconocido: '{q.Operador}'");
            }
        }

        // (=, a, _, x)
        private void Asignacion(Cuadruplo q)
        {
            bool destinoDec = TipoDe(q.Resultado) == TipoDato.Dec;
            string destino = Memoria(q.Resultado);

            if (EsLiteral(q.Arg1))
            {
                I($"mov {destino}, {Inmediato(q.Arg1, destinoDec)}");
            }
            else
            {
                I($"mov ax, {Memoria(q.Arg1)}");
                I($"mov {destino}, ax");
            }
        }

        // (int2real, a, _, t):  a x 10
        private void IntAReal(Cuadruplo q)
        {
            string t = Memoria(q.Resultado);
            if (EsLiteral(q.Arg1))
            {
                I($"mov {t}, {Inmediato(q.Arg1, true)}");   // constante: se resuelve en compilación
            }
            else
            {
                I($"mov ax, {Memoria(q.Arg1)}");
                I("mov bx, 10");
                I("imul bx");
                I($"mov {t}, ax");
            }
        }

        private bool ResultadoEsDec(Cuadruplo q) => TipoDe(q.Resultado) == TipoDato.Dec;

        // (+|-, a, b, t)
        private void Aditiva(Cuadruplo q, string instr)
        {
            bool dec = ResultadoEsDec(q);
            I($"mov ax, {Operando(q.Arg1, dec)}");
            I($"{instr} ax, {Operando(q.Arg2, dec)}");
            I($"mov {Memoria(q.Resultado)}, ax");
        }

        // (*, a, b, t)
        private void Multiplicacion(Cuadruplo q)
        {
            bool dec = ResultadoEsDec(q);
            I($"mov ax, {Operando(q.Arg1, dec)}");
            I($"mov bx, {Operando(q.Arg2, dec)}");
            I("imul bx");
            if (dec)
            {
                I("mov bx, 10");   // el producto lleva escala x100: se reescala a x10
                I("idiv bx");
            }
            I($"mov {Memoria(q.Resultado)}, ax");
        }

        // (/, a, b, t)
        private void Division(Cuadruplo q)
        {
            bool dec = ResultadoEsDec(q);
            if (dec)
            {
                I($"mov ax, {Operando(q.Arg1, true)}");
                I("mov bx, 10");   // se escala el dividendo antes de dividir
                I("imul bx");
                I($"mov bx, {Operando(q.Arg2, true)}");
                I("idiv bx");
            }
            else
            {
                I($"mov ax, {Operando(q.Arg1, false)}");
                I("cwd");
                I($"mov bx, {Operando(q.Arg2, false)}");
                I("idiv bx");
            }
            I($"mov {Memoria(q.Resultado)}, ax");
        }

        private static string SaltoCondicional(string op) => op switch
        {
            Op.Igual => "je",
            Op.Distinto => "jne",
            "<" => "jl",
            "<=" => "jle",
            ">" => "jg",
            ">=" => "jge",
            _ => throw new InvalidOperationException($"Operador relacional desconocido: {op}")
        };

        // (op_rel, a, b, t):  t = 1 si se cumple, 0 si no
        private void Relacional(Cuadruplo q)
        {
            bool dec = TipoDe(q.Arg1) == TipoDato.Dec || TipoDe(q.Arg2) == TipoDato.Dec;
            _k++;
            int k = _k;
            string t = Memoria(q.Resultado);

            I($"mov ax, {Operando(q.Arg1, dec)}");
            I($"cmp ax, {Operando(q.Arg2, dec)}");
            I($"{SaltoCondicional(q.Operador)} cierto{k}");
            I($"mov {t}, 0");
            I($"jmp finc{k}");
            Etiqueta($"cierto{k}");
            I($"mov {t}, 1");
            Etiqueta($"finc{k}");
        }

        // (if_false, t, _, L):  salto largo seguro (jne corto + jmp)
        private void IfFalse(Cuadruplo q)
        {
            _k++;
            int k = _k;
            I($"cmp {Memoria(q.Arg1)}, 0");
            I($"jne sigue{k}");
            I($"jmp {q.Resultado}");
            Etiqueta($"sigue{k}");
        }

        // (read, _, _, x)
        private void Lectura(Cuadruplo q)
        {
            bool dec = TipoDe(q.Resultado) == TipoDato.Dec;
            I(dec ? "call READ_REAL" : "call READ_INT");
            I($"mov {Memoria(q.Resultado)}, ax");
        }

        // (print, elemento, _, _)
        private void Impresion(Cuadruplo q)
        {
            if (EsCadena(q.Arg1))
            {
                int n = _indiceMensaje[QuitarComillas(q.Arg1)];
                I($"mov dx, offset msg{n}");
                I("call PRINT_STR");
                return;
            }

            bool dec = TipoDe(q.Arg1) == TipoDato.Dec;
            I($"mov ax, {Operando(q.Arg1, false)}");
            I(dec ? "call PRINT_REAL" : "call PRINT_INT");
        }
    }
}
