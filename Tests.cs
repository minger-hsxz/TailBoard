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
        var xml = new XmlSerializer(typeof(List<Entry>));
        var entries = new List<Entry> { new Entry { Host="dev", Path="/logs/a&b", Live=true }, new Entry() };
        using (var stream = new MemoryStream()) {
            xml.Serialize(stream, entries);
            stream.Position = 0;
            var saved = (List<Entry>)xml.Deserialize(stream);
            Check(saved.Count == 2 && saved[0].Live && saved[0].Path == entries[0].Path
                  && saved[0].Host == "dev" && !saved[1].Live, "Restore panels");
        }
        Console.WriteLine("All checks passed.");
    }
}
