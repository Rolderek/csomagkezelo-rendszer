using Csomagkuldo.Models;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using QRCoder;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Csomagkuldo.Helpers;

public static class PackageLabelPdf
{
    private static readonly CultureInfo Hungarian = CultureInfo.GetCultureInfo("hu-HU");

    public static byte[] Create(Package package)
    {
        using var document = new PdfDocument();
        document.Info.Title = "Csomagcímke – " + package.TrackingNumber;
        var page = document.AddPage();
        page.Width = XUnit.FromMillimeter(250);
        page.Height = XUnit.FromMillimeter(176);

        using var graphics = XGraphics.FromPdfPage(page);
        var titleFont = new XFont("Bungee", 23);
        var headingFont = new XFont("Bungee", 12);
        var smallFont = new XFont("Bungee", 10);

        const double left = 20;
        const double top = 20;
        const double header = 70;
        const double divider = 452;
        const double partiesDivider = 218;
        const double detailsTop = 264;
        const double footer = 367;
        double right = page.Width.Point - left;
        double bottom = page.Height.Point - top;
        double qrCenter = (divider + right) / 2;

        graphics.DrawRectangle(XPens.Black, left, top, right - left, bottom - top);
        graphics.DrawLine(XPens.Black, left, header, right, header);
        graphics.DrawLine(XPens.Black, divider, header, divider, footer);
        graphics.DrawLine(XPens.Black, left, partiesDivider, divider, partiesDivider);
        graphics.DrawLine(XPens.Black, divider, detailsTop, right, detailsTop);
        graphics.DrawLine(XPens.Black, left, footer, right, footer);

        graphics.DrawString("GRAND PACKAGE DELIVERY", titleFont, XBrushes.Black, left + 14, 53);
        const string labelTitle = "GPD CSOMAGCÍMKE";
        double labelTitleWidth = graphics.MeasureString(labelTitle, headingFont).Width;
        graphics.DrawString(labelTitle, headingFont, XBrushes.Black, right - 14 - labelTitleWidth, 51);

        double partyLeft = left + 14;
        double partyWidth = divider - partyLeft - 14;
        graphics.DrawString("CÍMZETT", headingFont, XBrushes.Black, partyLeft, header + 23);
        DrawParty(graphics, package.RecipientName, package.RecipientAddress, partyLeft, header + 45, partyWidth);
        graphics.DrawString("FELADÓ", headingFont, XBrushes.Black, partyLeft, partiesDivider + 23);
        DrawParty(graphics, package.SenderName, package.SenderAddress, partyLeft, partiesDivider + 45, partyWidth);

        const double qrSize = 152;
        DrawQrCode(graphics, package.TrackingNumber, qrCenter - qrSize / 2, header + 8, qrSize);
        const string qrCaption = "CSOMAGAZONOSÍTÓ QR-KÓD";
        double qrCaptionWidth = graphics.MeasureString(qrCaption, smallFont).Width;
        graphics.DrawString(qrCaption, smallFont, XBrushes.Black, qrCenter - qrCaptionWidth / 2, detailsTop - 14);

        string fee = package.ShippingCost.HasValue ? package.ShippingCost.Value.ToString("N0", Hungarian) + " Ft" : "Egyeztetendő";
        string pickup = (package.PickupDate.ToString("yyyy. MM. dd.") + " " + package.PickupSlot).TrimEnd();
        double detailsLeft = divider + 14;
        graphics.DrawString("Méret: " + package.Size + "    Tömeg: " + package.Weight.ToString("N0", Hungarian) + " g",
            smallFont, XBrushes.Black, detailsLeft, detailsTop + 26);
        graphics.DrawString("Szállítási díj: " + fee, smallFont, XBrushes.Black, detailsLeft, detailsTop + 51);
        graphics.DrawString("Felvétel: " + pickup, smallFont, XBrushes.Black, detailsLeft, detailsTop + 76);

        using var logoStream = typeof(PackageLabelPdf).Assembly.GetManifestResourceStream("Csomagkuldo.Assets.gpd-logo-bw.png")
            ?? throw new InvalidOperationException("A címkéhez tartozó logó nem található.");
        using var logo = XImage.FromStream(logoStream);
        const double logoHeight = 93;
        double logoWidth = logoHeight * logo.PixelWidth / logo.PixelHeight;
        graphics.DrawImage(logo, left + 14, footer + 11, logoWidth, logoHeight);
        double trackingLeft = left + logoWidth + 32;
        graphics.DrawString("CSOMAGAZONOSÍTÓ", headingFont, XBrushes.Black, trackingLeft, footer + 49);
        graphics.DrawString(package.TrackingNumber, headingFont, XBrushes.Black, trackingLeft, footer + 73);

        using var output = new MemoryStream();
        document.Save(output, false);
        return output.ToArray();
    }

    private static void DrawQrCode(XGraphics graphics, string trackingNumber, double x, double y, double size)
    {
        using var qrData = QRCodeGenerator.GenerateQrCode(trackingNumber, QRCodeGenerator.ECCLevel.M);
        var modules = qrData.ModuleMatrix;
        double moduleSize = size / modules.Count;
        for (int row = 0; row < modules.Count; row++)
        {
            for (int column = 0; column < modules.Count; column++)
            {
                if (modules[row][column])
                {
                    graphics.DrawRectangle(XBrushes.Black, x + column * moduleSize, y + row * moduleSize,
                        moduleSize, moduleSize);
                }
            }
        }
    }

    private static void DrawParty(XGraphics graphics, string name, string address, double x, double y, double width)
    {
        double fontSize = 12;
        var font = new XFont("Bungee", fontSize);
        var lines = WrapText(graphics, name, font, width);
        lines.AddRange(WrapText(graphics, address, font, width));
        while (lines.Count * (fontSize + 2) > 102 && fontSize > 7)
        {
            fontSize -= 0.5;
            font = new XFont("Bungee", fontSize);
            lines = WrapText(graphics, name, font, width);
            lines.AddRange(WrapText(graphics, address, font, width));
        }

        foreach (string line in lines)
        {
            graphics.DrawString(line, font, XBrushes.Black, x, y);
            y += fontSize + 2;
        }
    }

    private static List<string> WrapText(XGraphics graphics, string text, XFont font, double width)
    {
        var lines = new List<string>();
        string line = string.Empty;
        string normalizedText = Regex.Replace(text, @"\s+", " ").Trim();
        foreach (string word in normalizedText.Split(' '))
        {
            if (line.Length > 0 && graphics.MeasureString(line + word, font).Width > width)
            {
                lines.Add(line.TrimEnd());
                line = string.Empty;
            }
            foreach (char letter in word)
            {
                if (graphics.MeasureString(line + letter, font).Width > width)
                {
                    lines.Add(line.TrimEnd());
                    line = string.Empty;
                }
                line += letter;
            }
            line += " ";
        }
        lines.Add(line.TrimEnd());
        return lines;
    }
}
