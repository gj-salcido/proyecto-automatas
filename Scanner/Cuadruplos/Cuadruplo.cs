using System;
using System.Collections.Generic;
using System.Text;
using NanoRBCompiler.Semantico;

namespace NanoRBCompiler.Cuadruplos
{
    /// <summary>Operadores del código intermedio (Fase 4). Los relacionales usan su propio símbolo.</summary>
    public static class Op
    {
        public const string Asigna = ":=";
        public const string Suma = "+";
        public const string Resta = "-";
        public const string Mult = "*";
        public const string Div = "/";
        public const string Igual = "=";             // == en el código fuente
        public const string Distinto = "<>";         // != en el código fuente
        public const string IntAReal = "int2real";    // promoción whole -> dec
        public const string IfFalse = "if_false";     // (if_false, temporal, _, etiqueta)
        public const string Goto = "goto";            // (goto, _, _, etiqueta)
        public const string Label = "label";          // (label, etiqueta, _, _)
        public const string Read = "read";            // (read, _, _, variable)   <- gets
        public const string Print = "print";          // (print, elemento, _, _)  <- un elemento de puts
        public const string PrintNl = "println";      // (println, _, _, _)       <- fin de un puts (salto de línea)
    }

    /// <summary>Cuádruplo (operador, arg1, arg2, resultado). "_" significa campo vacío.</summary>
    public class Cuadruplo
    {
        public const string Vacio = "_";

        public string Operador { get; }
        public string Arg1 { get; }
        public string Arg2 { get; }
        public string Resultado { get; }
        public int LineaFuente { get; }

        public Cuadruplo(string operador, string arg1 = Vacio, string arg2 = Vacio, string resultado = Vacio, int lineaFuente = 0)
        {
            Operador = operador;
            Arg1 = arg1;
            Arg2 = arg2;
            Resultado = resultado;
            LineaFuente = lineaFuente;
        }

        public override string ToString() => $"({Operador}, {Arg1}, {Arg2}, {Resultado})";
    }

    /// <summary>Temporal generado por el compilador (t1, t2, ...) con su tipo.</summary>
    public class Temporal
    {
        public string Nombre { get; }
        public TipoDato Tipo { get; }
        public int CreadoEnCuadruplo { get; }   // número (base 1) del cuádruplo que lo define

        public Temporal(string nombre, TipoDato tipo, int creadoEn)
        {
            Nombre = nombre;
            Tipo = tipo;
            CreadoEnCuadruplo = creadoEn;
        }
    }

    public class ResultadoCuadruplos
    {
        public IReadOnlyList<Cuadruplo> Cuadruplos { get; }
        public IReadOnlyList<Temporal> Temporales { get; }

        public ResultadoCuadruplos(IReadOnlyList<Cuadruplo> cuadruplos, IReadOnlyList<Temporal> temporales)
        {
            Cuadruplos = cuadruplos;
            Temporales = temporales;
        }

        /// <summary>Lista numerada de cuádruplos y tabla de temporales (salida impresa que pide la Fase 4).</summary>
        public string ComoTexto()
        {
            var sb = new StringBuilder();
            sb.AppendLine("================ CÓDIGO INTERMEDIO: CUÁDRUPLOS ================");
            sb.AppendLine($"{"#",3}  {"Operador",-10} {"Arg 1",-12} {"Arg 2",-8} {"Resultado",-10}");
            sb.AppendLine(new string('-', 52));
            for (int i = 0; i < Cuadruplos.Count; i++)
            {
                var q = Cuadruplos[i];
                sb.AppendLine($"{i + 1,3}  {q.Operador,-10} {q.Arg1,-12} {q.Arg2,-8} {q.Resultado,-10}");
            }
            sb.AppendLine();
            sb.AppendLine("Tabla de temporales");
            sb.AppendLine($"{"Temporal",-9} {"Tipo",-6} {"Creado en #",-11}");
            sb.AppendLine(new string('-', 28));
            foreach (var t in Temporales)
                sb.AppendLine($"{t.Nombre,-9} {t.Tipo,-6} {t.CreadoEnCuadruplo,-11}");
            if (Temporales.Count == 0) sb.AppendLine("(sin temporales)");
            return sb.ToString();
        }
    }
}
