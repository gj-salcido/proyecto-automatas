using System;
using System.IO;
using System.Linq;
using System.Text;
using NanoRBCompiler.CodigoObjeto;
using NanoRBCompiler.Cuadruplos;
using NanoRBCompiler.Errores;
using NanoRBCompiler.Scanner;
using NanoRBCompiler.Semantico;
using NanoRBCompiler.Sintactico;
using NanoRBCompiler.TablaSimbolos;

/// <summary>
/// Compilador NanoRB -> ensamblador 8086 (EMU8086).
///
///   Scanner.exe programa.nrb [-o salida.asm] [--tokens]
///   Scanner.exe --demo        (demos de la Fase 3 con AST armado a mano)
///
/// Fases:  1 léxico -> 2 sintáctico -> 3 semántico -> 4 cuádruplos -> 6 código objeto
/// (la Fase 5, optimización, se omite).  Si una fase reporta errores, el compilador se detiene ahí.
/// </summary>
partial class Program
{
    static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;

        if (args.Length == 0 || args[0] is "-h" or "--help")
        {
            MostrarAyuda();
            return args.Length == 0 ? 1 : 0;
        }

        if (args[0] == "--demo")
        {
            EjecutarDemos();
            return 0;
        }

        string rutaFuente = args[0];
        string? rutaSalida = null;
        bool mostrarTokens = false;

        for (int i = 1; i < args.Length; i++)
        {
            if (args[i] == "-o" && i + 1 < args.Length) rutaSalida = args[++i];
            else if (args[i] == "--tokens") mostrarTokens = true;
            else
            {
                Console.WriteLine($"Opción desconocida: {args[i]}");
                MostrarAyuda();
                return 1;
            }
        }

        if (!File.Exists(rutaFuente))
        {
            Console.WriteLine($"No se encontró el archivo '{rutaFuente}'.");
            return 1;
        }

        rutaSalida ??= Path.ChangeExtension(rutaFuente, ".asm");
        return Compilar(File.ReadAllText(rutaFuente, Encoding.UTF8), Path.GetFileNameWithoutExtension(rutaFuente), rutaSalida, mostrarTokens);
    }

    static void MostrarAyuda()
    {
        Console.WriteLine("Compilador NanoRB -> 8086 (EMU8086)");
        Console.WriteLine("Uso:");
        Console.WriteLine("  Scanner.exe programa.nrb [-o salida.asm] [--tokens]");
        Console.WriteLine("  Scanner.exe --demo");
    }

    static int Compilar(string fuente, string nombrePrograma, string rutaAsm, bool mostrarTokens)
    {
        Console.WriteLine($"================ COMPILANDO '{nombrePrograma}' ================\n");

        // ---------- Fase 1: léxico ----------
        var tabla = new TablaSimbolosManager();
        var erroresLexicos = new ManejadorErrores();
        var tokens = new ScannerEngine(fuente, erroresLexicos, tabla).EscanearTodo();

        if (mostrarTokens)
        {
            foreach (var t in tokens) Console.WriteLine(t);
            Console.WriteLine();
        }

        erroresLexicos.ImprimirErrores();
        if (erroresLexicos.TieneErrores)
        {
            Console.WriteLine("\nCompilación detenida: hay errores léxicos.");
            return 1;
        }
        Console.WriteLine($"Fase 1 (léxico)     : OK, {tokens.Count} tokens.\n");

        // ---------- Fase 2: sintáctico ----------
        var parser = new Parser(tokens);
        var ast = parser.Analizar();
        if (ast == null)
        {
            parser.ImprimirErrores();
            Console.WriteLine("\nCompilación detenida: hay errores sintácticos.");
            return 1;
        }
        Console.WriteLine("Fase 2 (sintáctico) : OK.\n");

        // ---------- Fase 3: semántico ----------
        var semantico = new AnalizadorSemantico(tabla);
        semantico.ComprobarTipos(ast);
        if (semantico.TieneErrores)
        {
            semantico.ImprimirErrores();
            Console.WriteLine("\nCompilación detenida: hay errores semánticos.");
            return 1;
        }
        foreach (var adv in semantico.Advertencias) Console.WriteLine(adv);
        Console.WriteLine("Fase 3 (semántico)  : OK.\n");

        // ---------- Fase 4: código intermedio ----------
        tabla.AsignarOffsets();
        var cuadruplos = new GeneradorCuadruplos(tabla).Generar(ast);
        Console.WriteLine(cuadruplos.ComoTexto());

        // ---------- Fase 6: código objeto (la Fase 5 se omite) ----------
        var asm = new GeneradorASM(tabla, cuadruplos).Generar(nombrePrograma);
        File.WriteAllText(rutaAsm, asm.Codigo.Replace("\r\n", "\n").Replace("\n", "\r\n"), new UTF8Encoding(false));

        tabla.ImprimirTabla();
        Console.WriteLine(asm.Metricas());
        Console.WriteLine($"Código objeto generado en: {rutaAsm}");
        Console.WriteLine("Ábrelo en EMU8086 (File > Open), pulsa 'Emulate' y luego 'Run'.");
        return 0;
    }
}
