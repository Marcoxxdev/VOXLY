using System.Text;

/// <summary>Pliki panelu WWW (Panel/index.html, app.js, style.css, favicon.svg) wbudowane w VoxlyServer jako zasoby.</summary>
static class WebAssets
{
    static string Read(string name)
    {
        var asm = typeof(WebAssets).Assembly;
        using var s = asm.GetManifestResourceStream("www/" + name) ?? throw new FileNotFoundException("Brak zasobu panelu WWW: " + name);
        using var r = new StreamReader(s, Encoding.UTF8);
        return r.ReadToEnd();
    }

    public static readonly string Index = Read("index.html");
    public static readonly string Js = Read("app.js");
    public static readonly string Css = Read("style.css");
    public static readonly string Favicon = Read("favicon.svg");
}
