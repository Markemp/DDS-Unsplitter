namespace DDSUnsplitter;

class Program
{
    /// <returns>0, or 1 when it fails</returns>
    static int Main(string[] args)
    {
        if (args.Length == 0)
        {
            DisplayUsage();
            return 0;
        }

        try
        {
            string filename = "";
            bool useSafeName = false;
            bool clean = false;

            // Parse arguments
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-s" || args[i] == "--safe")
                    useSafeName = true;
                else if (args[i] == "-c" || args[i] == "--clean")
                    clean = true;
                else if (!args[i].StartsWith('-'))
                    filename = args[i];
            }

            if (string.IsNullOrEmpty(filename))
            {
                Console.WriteLine("Error: No filename specified");
                DisplayUsage();
                return 1;
            }

            if (clean && useSafeName)
            {
                Console.WriteLine("Error: --safe keeps the original files and --clean deletes them. Use one or the other.");
                return 1;
            }

            // Ensure we have a proper path by combining with current directory if no path provided
            if (!Path.IsPathRooted(filename) && !filename.StartsWith('.'))
                filename = Path.Combine(".", filename);

            string combinedFile = Library.DDSUnsplitter.Combine(filename, useSafeName);
            Console.WriteLine($"Combined file: {combinedFile}");

            if (clean)
            {
                Library.DDSUnsplitter.DeletePieces(filename);
                Console.WriteLine("Deleted the split files.");
            }
            return 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error: {ex.Message}");
            return 1;
        }
    }

    static void DisplayUsage()
    {
        Console.WriteLine("DDS-Unsplitter - A utility for combining split DDS texture files");
        Console.WriteLine("\nUsage:");
        Console.WriteLine("  DDS-Unsplitter.exe <filename> [options]");
        Console.WriteLine("\nParameters:");
        Console.WriteLine("  filename    The base name of the split DDS files to combine. Can be:");
        Console.WriteLine("              - Full path: C:\\textures\\file.dds");
        Console.WriteLine("              - Relative path: .\\file.dds");
        Console.WriteLine("              - Just filename: file.dds (will use current directory)");
        Console.WriteLine("              Extension is optional.");
        Console.WriteLine("\nOptions:");
        Console.WriteLine("  -s, --safe  Use this flag to prevent overwriting the original .dds file.");
        Console.WriteLine("              The word '.combined' will be added before the file extension.");
        Console.WriteLine("  -c, --clean Delete the split files (.dds.0, .dds.1, .dds.a...) once the texture is combined.");
        Console.WriteLine("              This includes the original header, so it can't be undone without extracting again.");
        Console.WriteLine("\nExamples:");
        Console.WriteLine("  DDS-Unsplitter.exe .\\texture.dds");
        Console.WriteLine("  DDS-Unsplitter.exe texture.dds --safe");
        Console.WriteLine("  DDS-Unsplitter.exe texture -s");
        Console.WriteLine("\nNote: Split files should be in the same directory and numbered sequentially (.0, .1, .2, etc.).");
        Console.WriteLine("      By default it will overwrite the .dds file with the combined one.");
        Console.WriteLine("      If the file has already been combined it'll skip processing it.");
    }
}
