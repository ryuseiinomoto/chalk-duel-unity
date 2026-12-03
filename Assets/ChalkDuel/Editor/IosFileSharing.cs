using System.IO;
using System.Text;
using System.Xml;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine;

namespace ChalkDuel.EditorTools
{
    /// <summary>
    /// iPhone 向けにビルドしたあと、Info.plist に UIFileSharingEnabled と LSSupportsOpeningDocumentsInPlace を true で足す。
    /// これでアプリの Documents（Application.persistentDataPath。プレイログの logs/ がある）が
    /// 「ファイル」アプリと Mac の Finder から見える（docs/touch-log-design.md の3章）。
    /// UnityEditor.iOS.Xcode は使わず、plist を XML としてそのまま直す（iOS の部品が無い Unity でもコンパイルが通るように）。
    /// tools/ios-build.sh で書き出した Info.plist に2つのキーが true で入るのを確かめた（2026-12-03）。実機の「ファイル」アプリで見えるかは未確認。
    /// </summary>
    public static class IosFileSharing
    {
        public static readonly string[] Keys = { "UIFileSharingEnabled", "LSSupportsOpeningDocumentsInPlace" };

        [PostProcessBuild(100)]
        public static void OnPostprocessBuild(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS) return;
            string plist = Path.Combine(path, "Info.plist");
            if (!File.Exists(plist))
            {
                Debug.LogWarning("[ChalkDuel] Info.plist が見つからない: " + plist);
                return;
            }
            File.WriteAllText(plist, AddTrueKeys(File.ReadAllText(plist), Keys), new UTF8Encoding(false));
            Debug.Log("[ChalkDuel] Info.plist にファイル共有のキーを足した: " + plist);
        }

        /// <summary>
        /// plist の XML（いちばん上の dict）に、keys を true で入れる。もうあれば値を true にする。ほかの中身はそのまま残す。
        /// </summary>
        public static string AddTrueKeys(string xml, string[] keys)
        {
            XmlDocument doc = new XmlDocument();
            doc.PreserveWhitespace = false;
            XmlReaderSettings rs = new XmlReaderSettings();
            rs.DtdProcessing = DtdProcessing.Parse; // DOCTYPE を残す
            rs.XmlResolver = null;                  // 外の DTD は読みにいかない
            using (XmlReader r = XmlReader.Create(new StringReader(xml), rs)) doc.Load(r);

            XmlElement dict = doc.DocumentElement != null ? doc.DocumentElement["dict"] : null;
            if (dict == null) throw new XmlException("plist の dict が見つからない");
            foreach (string key in keys)
            {
                XmlElement keyEl = null;
                foreach (XmlNode n in dict.ChildNodes)
                {
                    if (n is XmlElement e && e.Name == "key" && e.InnerText == key)
                    {
                        keyEl = e;
                        break;
                    }
                }
                XmlElement t = doc.CreateElement("true");
                if (keyEl == null)
                {
                    XmlElement k = doc.CreateElement("key");
                    k.InnerText = key;
                    dict.AppendChild(k);
                    dict.AppendChild(t);
                    continue;
                }
                XmlNode val = keyEl.NextSibling;
                while (val != null && !(val is XmlElement)) val = val.NextSibling;
                if (val != null) dict.ReplaceChild(t, val);
                else dict.AppendChild(t);
            }

            // DOCTYPE は .NET に書かせると、うしろに空の "[]" が付く。いったん外して、あとで同じ形で書き戻す
            string docType = null;
            XmlDocumentType dt = doc.DocumentType;
            if (dt != null)
            {
                docType = "<!DOCTYPE " + dt.Name;
                if (!string.IsNullOrEmpty(dt.PublicId)) docType += " PUBLIC \"" + dt.PublicId + "\" \"" + dt.SystemId + "\"";
                else if (!string.IsNullOrEmpty(dt.SystemId)) docType += " SYSTEM \"" + dt.SystemId + "\"";
                docType += ">";
                doc.RemoveChild(dt);
            }

            XmlWriterSettings ws = new XmlWriterSettings();
            ws.Indent = true;
            ws.IndentChars = "\t";
            ws.Encoding = new UTF8Encoding(false);
            string body;
            using (MemoryStream ms = new MemoryStream())
            {
                using (XmlWriter w = XmlWriter.Create(ms, ws)) doc.Save(w);
                body = new UTF8Encoding(false).GetString(ms.ToArray());
            }
            if (docType == null) return body;
            int decl = body.StartsWith("<?xml") ? body.IndexOf("?>") + 2 : 0;
            return body.Substring(0, decl) + (decl > 0 ? "\n" : "") + docType + "\n" + body.Substring(decl).TrimStart('\r', '\n');
        }
    }
}
