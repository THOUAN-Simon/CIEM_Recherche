using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace CEIM
{
    /// <summary>
    /// Un fichier CSV lisible par Excel et LibreOffice Calc en français :
    /// séparateur ';', virgule décimale, UTF-8 avec BOM (pour les accents).
    /// Chaque ligne est enregistrée sur le disque dès qu'elle est écrite.
    /// Aucun fichier existant n'est jamais écrasé.
    /// </summary>
    public class CsvFile : IDisposable
    {
        public const string Separator = ";";

        public string FilePath { get; }

        private readonly StreamWriter writer;

        private CsvFile(string path, FileMode mode)
        {
            FilePath = path;
            // Le BOM n'est écrit qu'au début d'un fichier vide (pas lors d'un ajout à la fin).
            writer = new StreamWriter(new FileStream(path, mode, FileAccess.Write, FileShare.Read),
                                      new UTF8Encoding(true));
        }

        /// <summary>
        /// Crée un nouveau fichier 'baseName.csv' dans 'folder'. Si ce nom existe déjà,
        /// essaie 'baseName_2.csv', 'baseName_3.csv'… Écrit l'en-tête.
        /// </summary>
        public static CsvFile CreateNew(string folder, string baseName, string header)
        {
            Directory.CreateDirectory(folder);
            for (int i = 1; ; i++)
            {
                string name = i == 1 ? baseName : $"{baseName}_{i}";
                string path = Path.Combine(folder, name + ".csv");
                if (File.Exists(path)) continue;
                var file = new CsvFile(path, FileMode.CreateNew); // CreateNew : erreur plutôt qu'écrasement
                file.WriteRaw(header);
                return file;
            }
        }

        /// <summary>
        /// Ouvre 'baseName.csv' dans 'folder' pour ajouter des lignes à la fin, sans rien effacer.
        /// L'en-tête n'est écrit que si le fichier est nouveau ou vide. Si le fichier existe avec un autre
        /// en-tête (colonnes changées), essaie 'baseName_2.csv', 'baseName_3.csv'… pour ne pas mélanger les formats.
        /// </summary>
        public static CsvFile OpenAppend(string folder, string baseName, string header)
        {
            Directory.CreateDirectory(folder);
            for (int i = 1; ; i++)
            {
                string name = i == 1 ? baseName : $"{baseName}_{i}";
                string path = Path.Combine(folder, name + ".csv");
                bool isNew = !File.Exists(path) || new FileInfo(path).Length == 0;
                if (!isNew && FirstLine(path) != header) continue;
                var file = new CsvFile(path, FileMode.Append);
                if (isNew) file.WriteRaw(header);
                return file;
            }
        }

        // Première ligne d'un fichier (le BOM éventuel est retiré).
        private static string FirstLine(string path)
        {
            using (var reader = new StreamReader(path, Encoding.UTF8, true)) return reader.ReadLine();
        }

        /// <summary>Écrit une ligne (les champs sont joints par ';') et l'enregistre sur le disque.</summary>
        public void WriteLine(params string[] fields) => WriteRaw(string.Join(Separator, fields));

        private void WriteRaw(string line)
        {
            writer.WriteLine(line);
            writer.Flush();
        }

        /// <summary>Nombre avec virgule décimale, quelle que soit la langue du casque. Ex. : Num(12.5f, "0.00") → "12,50".</summary>
        public static string Num(float value, string format) =>
            value.ToString(format, CultureInfo.InvariantCulture).Replace('.', ',');

        public void Dispose() => writer.Dispose();
    }
}
