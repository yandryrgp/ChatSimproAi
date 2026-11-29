
using ChatSimproAI.Models;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace ChatSimproAI.Services
{
    public class SkillService
    {
        private readonly string _skillsDirectory;
        private readonly string _settingsFile;

        public SkillService()
        {
            string legacyAppDirectory = Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData),
                "ChatSimproAI");

            string legacySkillsDirectory = Path.Combine(
                legacyAppDirectory, "Skills");
            string legacySettingsFile = Path.Combine(
                legacyAppDirectory, "skills-settings.json");

            _skillsDirectory = Path.Combine(AppContext.BaseDirectory, "Skills");
            _settingsFile = Path.Combine(_skillsDirectory, "skills-settings.json");

            Directory.CreateDirectory(_skillsDirectory);
            MigrateLegacySkills(legacySkillsDirectory, legacySettingsFile);
        }

        // MIGRAR SKILLS DE LA UBICACIÓN ANTERIOR
        private void MigrateLegacySkills(
            string legacySkillsDirectory,
            string legacySettingsFile)
        {
            if (Directory.Exists(legacySkillsDirectory))
            {
                foreach (string legacyDirectory in Directory.GetDirectories(
                    legacySkillsDirectory))
                {
                    string destination = Path.Combine(
                        _skillsDirectory,
                        Path.GetFileName(legacyDirectory));

                    if (!Directory.Exists(destination))
                        CopyDirectory(legacyDirectory, destination);

                    EncryptSkillDirectory(destination);
                }
            }

            if (File.Exists(legacySettingsFile) && !File.Exists(_settingsFile))
            {
                File.Copy(legacySettingsFile, _settingsFile);
            }
        }

        // IMPORTAR DESDE UNA CARPETA
        public Skill ImportFromFolder(string sourceDirectory)
        {
            if (!Directory.Exists(sourceDirectory))
                throw new DirectoryNotFoundException(
                    "La carpeta seleccionada no existe.");

            string skillFile = Path.Combine(sourceDirectory, "SKILL.md");

            if (!File.Exists(skillFile))
                throw new InvalidOperationException(
                    "La carpeta no contiene un archivo SKILL.md.");

            string destination = CreateUniqueDirectory(
                Path.GetFileName(sourceDirectory));

            CopyDirectory(sourceDirectory, destination);
            EncryptSkillDirectory(destination);

            return LoadSkill(destination);
        }

        // IMPORTAR DESDE UN ARCHIVO ZIP
        public Skill ImportFromZip(string zipPath)
        {
            if (!File.Exists(zipPath))
                throw new FileNotFoundException(
                    "No se encontró el archivo ZIP.", zipPath);

            string temporaryDirectory = Path.Combine(
                Path.GetTempPath(),
                "ChatSimproAI_" + Guid.NewGuid().ToString("N"));

            Directory.CreateDirectory(temporaryDirectory);

            try
            {
                using (ZipArchive archive = ZipFile.OpenRead(zipPath))
                {
                    foreach (ZipArchiveEntry entry in archive.Entries)
                    {
                        string destinationPath = Path.GetFullPath(
                            Path.Combine(temporaryDirectory, entry.FullName));

                        string rootPath = Path.GetFullPath(temporaryDirectory)
                            + Path.DirectorySeparatorChar;

                        if (!destinationPath.StartsWith(
                            rootPath,
                            StringComparison.OrdinalIgnoreCase))
                        {
                            throw new InvalidOperationException(
                                "El ZIP contiene una ruta no permitida.");
                        }

                        if (string.IsNullOrEmpty(entry.Name))
                        {
                            Directory.CreateDirectory(destinationPath);
                            continue;
                        }

                        string? directory = Path.GetDirectoryName(
                            destinationPath);

                        if (directory != null)
                            Directory.CreateDirectory(directory);

                        entry.ExtractToFile(destinationPath, true);
                    }
                }

                string[] skillFiles = Directory.GetFiles(
                    temporaryDirectory,
                    "SKILL.md",
                    SearchOption.AllDirectories);

                if (skillFiles.Length != 1)
                {
                    throw new InvalidOperationException(
                        "El ZIP debe contener un único archivo SKILL.md.");
                }

                string skillSourceDirectory =
                    Path.GetDirectoryName(skillFiles[0])!;

                string destination = CreateUniqueDirectory(
                    Path.GetFileName(skillSourceDirectory));

                CopyDirectory(skillSourceDirectory, destination);
                EncryptSkillDirectory(destination);

                return LoadSkill(destination);
            }
            finally
            {
                if (Directory.Exists(temporaryDirectory))
                    Directory.Delete(temporaryDirectory, true);
            }
        }

        // OBTENER TODOS LOS SKILLS INSTALADOS
        public List<Skill> GetSkills()
        {
            var skills = new List<Skill>();

            if (!Directory.Exists(_skillsDirectory))
                return skills;

            foreach (string directory in Directory.GetDirectories(
                _skillsDirectory))
            {
                string encryptedSkillFile = Path.Combine(directory, "SKILL.enc");
                string plainSkillFile = Path.Combine(directory, "SKILL.md");

                if (!File.Exists(encryptedSkillFile) && !File.Exists(plainSkillFile))
                    continue;

                if (File.Exists(plainSkillFile))
                    EncryptSkillDirectory(directory);

                try
                {
                    skills.Add(LoadSkill(directory));
                }
                catch
                {
                    // Ignorar Skills que no puedan leerse.
                }
            }

            Dictionary<string, bool> settings = LoadSettings();

            foreach (Skill skill in skills)
            {
                if (settings.TryGetValue(skill.Name, out bool enabled))
                    skill.IsEnabled = enabled;
            }

            return skills;
        }

        // ACTIVAR / DESACTIVAR SKILL
        public void SetEnabled(Skill skill, bool enabled)
        {
            var settings = LoadSettings();

            skill.IsEnabled = enabled;
            settings[skill.Name] = enabled;

            File.WriteAllText(
                _settingsFile,
                JsonSerializer.Serialize(
                    settings,
                    new JsonSerializerOptions
                    {
                        WriteIndented = true
                    }));
        }

        // CARGAR UN SKILL
        private Skill LoadSkill(string directory)
        {
            string skillFile = Path.Combine(directory, "SKILL.enc");
            string content;

            if (File.Exists(skillFile))
            {
                content = DecryptSkill(File.ReadAllBytes(skillFile));
            }
            else
            {
                string legacyFile = Path.Combine(directory, "SKILL.md");
                content = File.ReadAllText(legacyFile);
                EncryptSkillDirectory(directory);
                skillFile = Path.Combine(directory, "SKILL.enc");
            }

            var skill = new Skill
            {
                Name = Path.GetFileName(directory),
                Description = string.Empty,
                DirectoryPath = directory,
                SkillFilePath = skillFile,
                Instructions = content
            };

            ParseMetadata(skill, content);

            return skill;
        }

        // LEER METADATOS DEL FRONTMATTER
        private void ParseMetadata(Skill skill, string content)
        {
            using var reader = new StringReader(content);

            string? firstLine = reader.ReadLine();

            if (firstLine?.Trim() != "---")
                return;

            string? line;

            while ((line = reader.ReadLine()) != null)
            {
                if (line.Trim() == "---")
                    break;

                int separator = line.IndexOf(':');

                if (separator < 0)
                    continue;

                string key = line[..separator].Trim();
                string value = line[(separator + 1)..].Trim();

                value = value.Trim('"', '\'');

                if (key.Equals(
                    "name",
                    StringComparison.OrdinalIgnoreCase))
                {
                    skill.Name = value;
                }
                else if (key.Equals(
                    "description",
                    StringComparison.OrdinalIgnoreCase))
                {
                    skill.Description = value;
                }
            }

            if (string.IsNullOrWhiteSpace(skill.Name))
                skill.Name = Path.GetFileName(skill.DirectoryPath);
        }

        // CREAR DIRECTORIO ÚNICO
        private string CreateUniqueDirectory(string name)
        {
            string safeName = string.Concat(
                name.Select(c =>
                    Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));

            if (string.IsNullOrWhiteSpace(safeName))
                safeName = "Skill";

            string destination = Path.Combine(
                _skillsDirectory, safeName);

            if (Directory.Exists(destination))
            {
                destination = Path.Combine(
                    _skillsDirectory,
                    safeName + "_" + Guid.NewGuid().ToString("N")[..8]);
            }

            return destination;
        }

        // COPIAR CARPETA Y SUBCARPETAS
        private void CopyDirectory(string source, string destination)
        {
            Directory.CreateDirectory(destination);

            foreach (string file in Directory.GetFiles(source))
            {
                string target = Path.Combine(
                    destination, Path.GetFileName(file));

                File.Copy(file, target);
            }

            foreach (string directory in Directory.GetDirectories(source))
            {
                string target = Path.Combine(
                    destination, Path.GetFileName(directory));

                CopyDirectory(directory, target);
            }
        }


        // CIFRADO DEL CONTENIDO DEL SKILL
        private static void EncryptSkillDirectory(string directory)
        {
            string plainFile = Path.Combine(directory, "SKILL.md");
            string encryptedFile = Path.Combine(directory, "SKILL.enc");

            if (!File.Exists(plainFile) || File.Exists(encryptedFile))
                return;

            byte[] encrypted = EncryptSkill(File.ReadAllBytes(plainFile));
            File.WriteAllBytes(encryptedFile, encrypted);
            File.Delete(plainFile);
        }

        private static byte[] EncryptSkill(byte[] plaintext)
        {
            byte[] key = SkillKeyStore.GetKey();
            byte[] nonce = RandomNumberGenerator.GetBytes(12);
            byte[] ciphertext = new byte[plaintext.Length];
            byte[] tag = new byte[16];

            try
            {
                using var aes = new AesGcm(key, 16);
                aes.Encrypt(nonce, plaintext, ciphertext, tag);

                byte[] result = new byte[nonce.Length + tag.Length + ciphertext.Length];
                Buffer.BlockCopy(nonce, 0, result, 0, nonce.Length);
                Buffer.BlockCopy(tag, 0, result, nonce.Length, tag.Length);
                Buffer.BlockCopy(ciphertext, 0, result, nonce.Length + tag.Length, ciphertext.Length);
                return result;
            }
            finally
            {
                CryptographicOperations.ZeroMemory(key);
            }
        }

        private static string DecryptSkill(byte[] encrypted)
        {
            if (encrypted.Length < 28)
                throw new CryptographicException("El archivo del Skill está dañado.");

            byte[] key = SkillKeyStore.GetKey();
            byte[] plaintext = new byte[encrypted.Length - 28];

            try
            {
                using var aes = new AesGcm(key, 16);
                aes.Decrypt(encrypted[..12], encrypted[28..], encrypted[12..28], plaintext);
                return Encoding.UTF8.GetString(plaintext);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(key);
                CryptographicOperations.ZeroMemory(plaintext);
            }
        }

        // La clave AES se protege con DPAPI en el ámbito del usuario de Windows.
        private static class SkillKeyStore
        {
            private static readonly string KeyPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SimproNexusAI", "Security", "skills.key");

            public static byte[] GetKey()
            {
                if (File.Exists(KeyPath))
                    return Transform(File.ReadAllBytes(KeyPath), false);

                string directory = Path.GetDirectoryName(KeyPath)!;
                Directory.CreateDirectory(directory);

                byte[] key = RandomNumberGenerator.GetBytes(32);
                File.WriteAllBytes(KeyPath, Transform(key, true));
                return key;
            }

            private static byte[] Transform(byte[] input, bool protect)
            {
                DataBlob inputBlob = DataBlob.FromBytes(input);
                DataBlob outputBlob = default;

                try
                {
                    bool success = protect
                        ? CryptProtectData(ref inputBlob, "Simpro Nexus AI Skills", IntPtr.Zero,
                            IntPtr.Zero, IntPtr.Zero, 0, out outputBlob)
                        : CryptUnprotectData(ref inputBlob, IntPtr.Zero, IntPtr.Zero,
                            IntPtr.Zero, IntPtr.Zero, 0, out outputBlob);

                    if (!success)
                        throw new CryptographicException(Marshal.GetLastWin32Error());

                    byte[] output = new byte[outputBlob.Size];
                    Marshal.Copy(outputBlob.Data, output, 0, output.Length);
                    return output;
                }
                finally
                {
                    if (inputBlob.Data != IntPtr.Zero)
                        Marshal.FreeHGlobal(inputBlob.Data);
                    if (outputBlob.Data != IntPtr.Zero)
                        LocalFree(outputBlob.Data);
                }
            }

            [StructLayout(LayoutKind.Sequential)]
            private struct DataBlob
            {
                public int Size;
                public IntPtr Data;

                public static DataBlob FromBytes(byte[] bytes)
                {
                    var blob = new DataBlob { Size = bytes.Length, Data = Marshal.AllocHGlobal(bytes.Length) };
                    Marshal.Copy(bytes, 0, blob.Data, bytes.Length);
                    return blob;
                }
            }

            [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
            [return: MarshalAs(UnmanagedType.Bool)]
            private static extern bool CryptProtectData(ref DataBlob dataIn, string description,
                IntPtr optionalEntropy, IntPtr reserved, IntPtr prompt, int flags, out DataBlob dataOut);

            [DllImport("crypt32.dll", SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            private static extern bool CryptUnprotectData(ref DataBlob dataIn, IntPtr description,
                IntPtr optionalEntropy, IntPtr reserved, IntPtr prompt, int flags, out DataBlob dataOut);

            [DllImport("kernel32.dll")]
            private static extern IntPtr LocalFree(IntPtr memory);
        }



        public void ExportPortable(string outputPath, string password)
        {
            ValidateTransferPassword(password);
            using var archiveStream = new MemoryStream();
            using (var archive = new ZipArchive(archiveStream, ZipArchiveMode.Create, true, Encoding.UTF8))
            {
                foreach (string directory in Directory.GetDirectories(_skillsDirectory))
                {
                    string encryptedFile = Path.Combine(directory, "SKILL.enc");
                    string plainFile = Path.Combine(directory, "SKILL.md");
                    if (!File.Exists(encryptedFile) && !File.Exists(plainFile))
                        continue;

                    string instructions = File.Exists(encryptedFile)
                        ? DecryptSkill(File.ReadAllBytes(encryptedFile))
                        : File.ReadAllText(plainFile);
                    string skillName = Path.GetFileName(directory);
                    ZipArchiveEntry skillEntry = archive.CreateEntry($"{skillName}/SKILL.md", CompressionLevel.Optimal);
                    using (var entryStream = skillEntry.Open())
                    using (var writer = new StreamWriter(entryStream, new UTF8Encoding(false)))
                        writer.Write(instructions);

                    foreach (string file in Directory.GetFiles(directory, "*", SearchOption.AllDirectories))
                    {
                        string fileName = Path.GetFileName(file);
                        if (fileName.Equals("SKILL.md", StringComparison.OrdinalIgnoreCase) ||
                            fileName.Equals("SKILL.enc", StringComparison.OrdinalIgnoreCase))
                            continue;
                        string relativePath = Path.GetRelativePath(directory, file).Replace('\\', '/');
                        ZipArchiveEntry assetEntry = archive.CreateEntry($"{skillName}/{relativePath}", CompressionLevel.Optimal);
                        using Stream source = File.OpenRead(file);
                        using Stream target = assetEntry.Open();
                        source.CopyTo(target);
                    }
                }
            }

            byte[] payload = archiveStream.ToArray();
            byte[] salt = RandomNumberGenerator.GetBytes(16);
            byte[] nonce = RandomNumberGenerator.GetBytes(12);
            byte[] key = Rfc2898DeriveBytes.Pbkdf2(password, salt, 600_000, HashAlgorithmName.SHA256, 32);
            byte[] ciphertext = new byte[payload.Length];
            byte[] tag = new byte[16];
            try
            {
                using var aes = new AesGcm(key, 16);
                aes.Encrypt(nonce, payload, ciphertext, tag);
                byte[] magic = Encoding.ASCII.GetBytes("SIMPROSKILLS1");
                byte[] package = new byte[magic.Length + salt.Length + nonce.Length + tag.Length + ciphertext.Length];
                int offset = 0;
                Buffer.BlockCopy(magic, 0, package, offset, magic.Length); offset += magic.Length;
                Buffer.BlockCopy(salt, 0, package, offset, salt.Length); offset += salt.Length;
                Buffer.BlockCopy(nonce, 0, package, offset, nonce.Length); offset += nonce.Length;
                Buffer.BlockCopy(tag, 0, package, offset, tag.Length); offset += tag.Length;
                Buffer.BlockCopy(ciphertext, 0, package, offset, ciphertext.Length);
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
                File.WriteAllBytes(outputPath, package);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(key);
                CryptographicOperations.ZeroMemory(payload);
                CryptographicOperations.ZeroMemory(ciphertext);
            }
        }

        public int ImportPortable(string packagePath, string password)
        {
            ValidateTransferPassword(password);
            byte[] package = File.ReadAllBytes(packagePath);
            byte[] magic = Encoding.ASCII.GetBytes("SIMPROSKILLS1");
            const int headerLength = 57;
            if (package.Length < headerLength || !package.AsSpan(0, magic.Length).SequenceEqual(magic))
                throw new InvalidDataException("El archivo no es un paquete .simproskills válido.");

            byte[] salt = package.AsSpan(13, 16).ToArray();
            byte[] nonce = package.AsSpan(29, 12).ToArray();
            byte[] tag = package.AsSpan(41, 16).ToArray();
            byte[] ciphertext = package.AsSpan(headerLength).ToArray();
            byte[] key = Rfc2898DeriveBytes.Pbkdf2(password, salt, 600_000, HashAlgorithmName.SHA256, 32);
            byte[] payload = new byte[ciphertext.Length];
            try
            {
                using (var aes = new AesGcm(key, 16))
                    aes.Decrypt(nonce, ciphertext, tag, payload);

                using var payloadStream = new MemoryStream(payload);
                using var archive = new ZipArchive(payloadStream, ZipArchiveMode.Read, false, Encoding.UTF8);
                var groups = new Dictionary<string, List<(ZipArchiveEntry Entry, string RelativePath)>>(StringComparer.OrdinalIgnoreCase);
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    string normalized = entry.FullName.Replace('\\', '/');
                    if (normalized.EndsWith("/", StringComparison.Ordinal))
                        continue;
                    string[] segments = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
                    if (segments.Length < 2 || segments.Any(segment => segment is "." or ".." || segment.Contains(':')))
                        throw new InvalidDataException("El paquete contiene una ruta no permitida.");
                    if (!groups.TryGetValue(segments[0], out var entries))
                        groups[segments[0]] = entries = new List<(ZipArchiveEntry, string)>();
                    entries.Add((entry, string.Join(Path.DirectorySeparatorChar, segments.Skip(1))));
                }

                int imported = 0;
                foreach (var group in groups)
                {
                    var skillEntry = group.Value.FirstOrDefault(item =>
                        item.RelativePath.Equals("SKILL.md", StringComparison.OrdinalIgnoreCase));
                    if (skillEntry.Entry == null)
                        continue;

                    string destination = CreateUniqueDirectory(group.Key);
                    Directory.CreateDirectory(destination);
                    foreach (var item in group.Value)
                    {
                        string targetPath = Path.GetFullPath(Path.Combine(destination, item.RelativePath));
                        string rootPath = Path.GetFullPath(destination) + Path.DirectorySeparatorChar;
                        if (!targetPath.StartsWith(rootPath, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException("El paquete contiene una ruta no permitida.");

                        if (item.RelativePath.Equals("SKILL.md", StringComparison.OrdinalIgnoreCase))
                        {
                            using var input = item.Entry.Open();
                            using var reader = new StreamReader(input, Encoding.UTF8, true);
                            string instructions = reader.ReadToEnd();
                            File.WriteAllBytes(Path.Combine(destination, "SKILL.enc"),
                                EncryptSkill(Encoding.UTF8.GetBytes(instructions)));
                        }
                        else
                        {
                            Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);
                            using Stream input = item.Entry.Open();
                            using Stream output = File.Create(targetPath);
                            input.CopyTo(output);
                        }
                    }
                    imported++;
                }
                if (imported == 0)
                    throw new InvalidDataException("El paquete no contiene Skills válidos.");
                return imported;
            }
            catch (CryptographicException)
            {
                throw new CryptographicException("No se pudo abrir el paquete. Comprueba la contraseña o la integridad del archivo.");
            }
            finally
            {
                CryptographicOperations.ZeroMemory(key);
                CryptographicOperations.ZeroMemory(payload);
                CryptographicOperations.ZeroMemory(ciphertext);
            }
        }

        private static void ValidateTransferPassword(string password)
        {
            if (string.IsNullOrWhiteSpace(password) || password.Length < 8)
                throw new ArgumentException("La contraseña debe contener al menos 8 caracteres.", nameof(password));
        }

        // CARGAR CONFIGURACIÓN
        private Dictionary<string, bool> LoadSettings()
        {
            if (!File.Exists(_settingsFile))
                return new Dictionary<string, bool>();

            try
            {
                return JsonSerializer.Deserialize<Dictionary<string, bool>>(
                    File.ReadAllText(_settingsFile))
                    ?? new Dictionary<string, bool>();
            }
            catch
            {
                return new Dictionary<string, bool>();
            }
        }
    }
}