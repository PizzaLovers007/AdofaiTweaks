using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Text;
using AdofaiTweaks.Translation;
using ExcelDataReader;
using LiteDB;

namespace AdofaiTweaks.Generator
{
    /// <summary>
    /// Generates an <c>AdofaiTweaks.Strings.dll</c> containing a class
    /// <c>TranslationKeys</c> that holds all the translation keys in the
    /// downloaded translations spreadsheet.
    /// </summary>
    internal abstract class TranslationGenerator
    {
        /// <summary>
        /// Entry point.
        /// </summary>
        public static void Main() {
            GenerateDatabase();
            GenerateKeyClass();
        }

        private static void GenerateDatabase() {
            const string dbPath = "TweakStrings.db";
            const string tempDbPath = dbPath + ".tmp";

            // Build into a temporary database so a failed generation never
            // leaves the existing TweakStrings.db empty.
            try {
                if (File.Exists(tempDbPath)) {
                    File.Delete(tempDbPath);
                }

                using (var db = new LiteDatabase(tempDbPath)) {
                    var collection = db.GetCollection<TweakString>();
                    using (var stream = File.OpenRead("translations.xlsx"))
                    using (var excelReader = ExcelReaderFactory.CreateReader(stream)) {
                        var dataSet = excelReader.AsDataSet(new ExcelDataSetConfiguration() {
                            ConfigureDataTable = (_) => new ExcelDataTableConfiguration() {
                                UseHeaderRow = true,
                            },
                        });
                        foreach (DataTable table in dataSet.Tables) {
                            // Skip the dashboard sheet as it is just used for
                            // translators to know what needs to be translated
                            if (table.TableName == "DASHBOARD") {
                                continue;
                            }

                            collection.InsertBulk(ReadTweakStrings(table));
                        }
                    }
                    db.Commit();
                }

                // Verify the new database is readable before replacing the old one.
                using (var db = new LiteDatabase(tempDbPath)) {
                    if (db.GetCollection<TweakString>().Count() == 0) {
                        throw new InvalidOperationException("Generated TweakStrings.db is empty.");
                    }
                }

                File.Copy(tempDbPath, dbPath, true);
            } finally {
                if (File.Exists(tempDbPath)) {
                    File.Delete(tempDbPath);
                }
            }
        }

        private static IEnumerable<TweakString> ReadTweakStrings(DataTable table) {
            var tweakNameUpperCamel = PascalToUpperCamel(table.TableName);
            foreach (var row in table.Select()) {
                var key = tweakNameUpperCamel + "_" + (row["KEY"] as string);
                foreach (LanguageEnum language in Enum.GetValues(typeof(LanguageEnum))) {
                    yield return new TweakString() {
                        Key = key,
                        Content = row[language.ToString()] as string,
                        Language = language,
                    };
                }
            }
        }

        private static void GenerateKeyClass() {
            var parameters = new CompilerParameters() {
                GenerateExecutable = false,
                OutputAssembly = "AdofaiTweaks.Strings.dll",
            };

            var sb = new StringBuilder();
            sb.Append("namespace AdofaiTweaks.Strings { ");
            sb.Append("public class TranslationKeys { ");

            using (var stream = File.OpenRead("translations.xlsx"))
            using (var excelReader = ExcelReaderFactory.CreateReader(stream)) {
                var dataSet = excelReader.AsDataSet(new ExcelDataSetConfiguration() {
                    ConfigureDataTable = (_) => new ExcelDataTableConfiguration() {
                        UseHeaderRow = true,
                    },
                });
                foreach (DataTable table in dataSet.Tables) {
                    // Skip the dashboard sheet as it is just used for
                    // translators to know what needs to be translated
                    if (table.TableName == "DASHBOARD") {
                        continue;
                    }

                    var tweakName = table.TableName;
                    var tweakNameUpperCamel = PascalToUpperCamel(table.TableName);
                    sb.Append("public class ").Append(tweakName).Append(" { ");
                    foreach (var row in table.Select()) {
                        var shortKey = (row["KEY"] as string).ToUpper();
                        if (shortKey.StartsWith("I_")) {
                            // Ignore key if we don't want to generate code for
                            // it
                            continue;
                        }
                        var fullKey = tweakNameUpperCamel + "_" + shortKey;
                        sb.AppendFormat("public static string {0} = \"{1}\"; ", shortKey, fullKey);
                    }
                    sb.Append("} ");
                }
            }

            sb.Append("} }");

            CodeDomProvider.CreateProvider("CSharp").CompileAssemblyFromSource(
                parameters,
                sb.ToString());
        }

        private static string PascalToUpperCamel(string s) {
            if (string.IsNullOrEmpty(s)) {
                return s;
            }
            var sb = new StringBuilder();
            sb.Append(s[0]);
            for (var i = 1; i < s.Length; i++) {
                if (char.IsUpper(s[i])) {
                    sb.Append('_').Append(s[i]);
                } else {
                    sb.Append(char.ToUpper(s[i]));
                }
            }
            return sb.ToString();
        }
    }
}
