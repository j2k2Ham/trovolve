// Dumps every metadata tag of every file in a folder, one line per tag: file, directory, tag, description.
using MetadataExtractor;
var folder = args[0];
foreach (var f in System.IO.Directory.GetFiles(folder).OrderBy(x => x))
{
    var name = Path.GetFileName(f);
    if (f.EndsWith(".AAE", StringComparison.OrdinalIgnoreCase)) { Console.WriteLine($"{name}\tAAE\tlength\t{new FileInfo(f).Length}"); continue; }
    try
    {
        foreach (var d in ImageMetadataReader.ReadMetadata(f))
            foreach (var t in d.Tags)
                Console.WriteLine($"{name}\t{d.Name}\t{t.Name}\t{t.Description?.Replace('\t',' ').Replace('\n',' ')}");
    }
    catch (Exception ex) { Console.WriteLine($"{name}\tERROR\t{ex.GetType().Name}\t{ex.Message}"); }
}
