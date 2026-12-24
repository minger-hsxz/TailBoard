using System;
using System.IO;
using System.Collections.Generic;
using System.Xml.Serialization;

class Tests {
    static void Check(bool result, string name) {
        if (!result) throw new Exception(name);
    }

    static void Main() {
        Check(Pane.Valid("dev-box") && Pane.Valid("me@example.org"), "SSH destinations");
        Check(!Pane.Valid("-V") && !Pane.Valid("bad host"), "Invalid destinations");
        var pending = new System.Text.StringBuilder();
        Check(Pane.LatestFrame(pending,"GPU") == null, "Incomplete snapshot");
        Check(Pane.LatestFrame(pending,"0\u001eGPU1\u001eGPU") == "GPU1", "Latest snapshot");
        Check(Pane.LatestFrame(pending,"2\u001e") == "GPU2", "Split snapshot");
        Check(Pane.Command(new Entry()).StartsWith("tail "), "Default mode");
        string gpu = Pane.Command(new Entry {Gpu=true, Path="/ignored"});
        Check(gpu.Contains("nvitop --once") && !gpu.Contains("/ignored"), "GPU command");
        Check(gpu.Contains("conda info --base") && gpu.Contains("$HOME/miniconda3")
              && gpu.IndexOf("conda info") < gpu.IndexOf("while :;")
              && !gpu.Contains("\r"), "Conda discovery before GPU polling");
        var cards=GpuChart.Parse("|  0 Demo GPU On | PCI |\n| 20% 50C P2 100W / 250W | 8192MiB / 32GiB | 65% Default |");
        Check(cards.Count==1 && cards[0].Util==65 && Math.Abs(cards[0].Used-8.0)<0.01, "Mixed GPU units");
        Check(GpuChart.Parse("driver error").Count==0, "Raw fallback");
        var xml = new XmlSerializer(typeof(List<Entry>));
        var entries = new List<Entry> { new Entry { Host="dev", Path="/logs/a&b", Live=true, Gpu=true }, new Entry() };
        using (var stream = new MemoryStream()) {
            xml.Serialize(stream, entries);
            stream.Position = 0;
            var saved = (List<Entry>)xml.Deserialize(stream);
            Check(saved.Count == 2 && saved[0].Live && saved[0].Gpu && !saved[1].Gpu && saved[0].Path == entries[0].Path
                  && saved[0].Host == "dev" && !saved[1].Live, "Restore panels");
        }
        Console.WriteLine("All checks passed.");
    }
}
