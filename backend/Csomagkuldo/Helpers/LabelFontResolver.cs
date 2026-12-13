using PdfSharp.Fonts;

namespace Csomagkuldo.Helpers;

public class LabelFontResolver : IFontResolver
{
    public FontResolverInfo ResolveTypeface(string familyName, bool isBold, bool isItalic)
    {
        if (familyName == "Bungee")
        {
            return new FontResolverInfo("bungee");
        }
        return new FontResolverInfo(isBold ? "arial-bold" : "arial", false, isItalic);
    }

    public byte[] GetFont(string faceName)
    {
        if (faceName == "bungee")
        {
            using var stream = typeof(LabelFontResolver).Assembly.GetManifestResourceStream("Csomagkuldo.Assets.Bungee-Regular.ttf")
                ?? throw new InvalidOperationException("A címke betűkészlete nem található.");
            using var output = new MemoryStream();
            stream.CopyTo(output);
            return output.ToArray();
        }
        string fileName = faceName == "arial-bold" ? "arialbd.ttf" : "arial.ttf";
        string fontDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        return File.ReadAllBytes(Path.Combine(fontDirectory, fileName));
    }
}
