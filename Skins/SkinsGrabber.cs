using System.Text.Json;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Processing;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Png;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;


namespace StreamerHeads.Skins
{
    internal class SkinsGrabber
    {
        // === PUBLIC ===============================================================

        public static void Init()
        {
            App.Log($"\t| Temp path: {TEMP_SKINS_DIR}");
            App.Log($"\t| Heads saving path: {HEADS_SKINS_DIR}");
            httpClient.MaxResponseContentBufferSize = 64 * 1024;
            httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
            App.Success("\t| SkinGrabber inited!");
        }

        public static async Task SkinCommandHandle(string user, List<string> args, Twitch.ReplySender reply) {
            App.Log($"[SkinGrabber] {user}'s command handled by SkinGrabber");

            string? url = "";
            Regex regex = new Regex(@"[A-Za-z0-9_/:. ]");
            foreach (string s in args) url += s;
                url = new string(url.Where(c => regex.IsMatch($"{c}")).ToArray());
            App.Log($"[SkinGrabber] Cleared command arguments are: '{url}'");

            if (!await AddSkin(user, url, reply)) return;

            int[] result = await App.SendSkin(user, reply);
            if (result.Length < 2 || result[0] < 1)
                reply.Invoke("💢 Не удалось добавить голову на экран. Попробуйте ещё раз!");
            else
                reply.Invoke("✅ Голова успешно добавлена!");
        }



        // === PRIVATE ==============================================================

        private static string TEMP_SKINS_DIR = Path.Combine(Path.GetTempPath(), "StreamerHeads");
        private static string HEADS_SKINS_DIR = Path.Combine(AppContext.BaseDirectory, "wwwroot", "heads");

        private static readonly HttpClient httpClient = new HttpClient();

        private static async Task<bool> AddSkin(string user, string skin, Twitch.ReplySender reply)
        {
            try
            {
                Image? skinImg = skin switch
                {
                    _ when string.IsNullOrEmpty(skin) => null,
                    _ when skin.Contains("clovi.ru") => await grabSkinByClovi(skin),
                    _ when skin.Contains("namemc.com") => await grabSkinByNameMC(skin),
                    _ => await grabSkinByUsername(skin)
                };

                App.Success($"[SkinGrabber] {user}'s skin ('{skin}') downloaded!");

                if (!Directory.Exists(HEADS_SKINS_DIR)) Directory.CreateDirectory(HEADS_SKINS_DIR);
                if (skinImg == null) {
                    if (!File.Exists(Path.Combine(HEADS_SKINS_DIR, $"{user}0.png")))
                    {
                        File.Copy(Path.Combine(HEADS_SKINS_DIR, "steve0.png"), Path.Combine(HEADS_SKINS_DIR, $"{user}0.png"));
                        File.Copy(Path.Combine(HEADS_SKINS_DIR, "steve1.png"), Path.Combine(HEADS_SKINS_DIR, $"{user}1.png"));
                    }
                } else {
                    cropImage(skinImg, new Rectangle(8, 8, 8, 8), Path.Combine(HEADS_SKINS_DIR, $"{user}0.png"));
                    cropImage(skinImg, new Rectangle(40, 8, 8, 8), Path.Combine(HEADS_SKINS_DIR, $"{user}1.png"));
                }
                App.Success($"[SkinGrabber] {user}'s skin successful croped!");
                return true;
            }
            catch (SkinGrabberException e)
            {
                e.Print(reply);
                return false;
            }
            catch (Exception e)
            {
                reply.Invoke("💢 Что-то пошло нетак при обработке запроса, пожалуйста проверьте корректность введенных данных!");
                App.Error($"[SkinGrabber] Wrong skin. Unexpected exeption: {e.Message}");
                return false;
            }
        }

        private static void cropImage(Image img, Rectangle cropArea, string path)
        {
            img.Clone(ctx => ctx.Crop(cropArea)).Save(path);
        }

        private static async Task<Image> grabSkinByUsername(string name, int tryCount = 0)
        {
            if (!Regex.IsMatch(name, @"^[A-Za-z0-9_]{1,16}$")) throw new SkinGrabberException($"Имя '{name}' невалидно. Проверьте коректность введенных данных");
            App.Log($"[SkinGrabber] Grabbing skin from {name}(try={tryCount}) account");
            try
            {
                UserInfo? uuid = await httpClient.GetFromJsonAsync<UserInfo>($"https://api.mojang.com/users/profiles/minecraft/{name}");
                if (uuid == null || uuid.id == null)
                    throw new SkinGrabberException("Не удаеться найти UUID этого аккаунта в библиотеке Mojang, проверьте корректность введенных данных");
                App.Log($"[SkinGrabber] Account {name}(try={tryCount}) uuid '{uuid.id}'");

                UserInfo? userInfo = await httpClient.GetFromJsonAsync<UserInfo>($"https://sessionserver.mojang.com/session/minecraft/profile/{uuid.id}");
                if (userInfo == null ||
                    userInfo.properties == null ||
                    userInfo.properties.Count == 0 ||
                    string.IsNullOrEmpty(userInfo.properties[0].value))
                    throw new SkinGrabberException("Не удаеться обработать информацию об аккаунте в библиотеке Mojang, проверьте корректность введенных данных");
                App.Log($"[SkinGrabber] {name}'s(try={tryCount}) skin data downloaded!");

                byte[] blob = Convert.FromBase64String(userInfo.properties[0].value);
                string json = Encoding.UTF8.GetString(blob);
                UserInfo? skinInfo = JsonSerializer.Deserialize<UserInfo>(json);

                if (skinInfo == null ||
                    skinInfo.textures == null ||
                    skinInfo.textures.SKIN == null ||
                    string.IsNullOrEmpty(skinInfo.textures.SKIN.url))
                    throw new SkinGrabberException("Не удалось найти этот скин в библиотеке Mojang, проверьте корректность введенных данных");
                return await getFileFromWeb(skinInfo.textures.SKIN.url);
            }
            catch (HttpRequestException ex) 
            {
                if (ex.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
                {
                    if (tryCount > 10) throw new SkinGrabberException("Не удалось сказать скин после 10 попыток. Пожалуйста попробуйте позже");
                    await Task.Delay(500);
                    return await grabSkinByUsername(name, tryCount + 1);
                }
                if (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
                    throw new SkinGrabberException("Не удолось найти аккаунт по указаным данным, проверьте корректность введенных данных");
                App.Error($"[SkinGrabber] Web exception: {ex.Message}");
                throw new SkinGrabberException($"Необработаная веб ошибка: Status code {ex.StatusCode}");
            }
        }

        private static async Task<Image> grabSkinByNameMC(string url) // CHANGE URL ALGO
        {
            App.Log($"[SkinGrabber] Grabbing skin from NameMC {url}");
            url = url.StartsWith("http") ? url : "https://" + url;
            string[] parts = url.Split('/');

            if (parts.Length != 5) 
                throw new SkinGrabberException("Ссылка введена некоректа! Это должна быть либо ссылка на профиль NameMC, либо ссылка на страницу скина c NameMC, либо на сам файл с NameMC");
            
            string p4 = parts[4];
            if (p4[p4.Length - 2] == '.') return await grabSkinByUsername(p4.Substring(0, p4.Length - 3));

            url = "https://s.namemc.com/i/" + p4 + (p4.EndsWith(".png") ? "" : ".png");
            return await getFileFromWeb(url);
        }

        private static async Task<Image> grabSkinByClovi(string url) // CHANGE URL ALGO
        {
            App.Log($"[SkinGrabber] Grabbing skin from clovi {url}");
            if (url.Contains("clovi.ru/api/file/"))
            {
                string[] parts = url.Split('/');
                url = "https://clovi.ru/api/file/" + parts[parts.Length - 1];

                Image skinImg = await getFileFromWeb(url);
                IImageFormat? format = skinImg.Metadata.DecodedImageFormat;

                if (skinImg != null && format != null
                       && format == PngFormat.Instance
                       && skinImg.Width == 64
                       && skinImg.Height == 64)
                    return skinImg;
                throw new SkinGrabberException("Формат предоставленого файла некоректен! Это должем быть файл 64 на 64 формата png");
            }
            throw new SkinGrabberException("Ссылка введена некоректа! Это должна быть ссылка на файл формата clovi.ru/api/file/");
        }

        private static async Task<Image> getFileFromWeb(string url)
        {
            App.Log($"[SkinGrabber] Try to download '{url}'");
            return await asyncDownloadFile(url);
        }

        private static async Task<Image> asyncDownloadFile(string url)
        {
            return Image.Load(await httpClient.GetByteArrayAsync(url));
        }
    }
    record UserInfo
    {
        public string id { get; set; }
        public List<UserInfo> properties { get; set; }
        public string value { get; set; }
        public string name { get; set; }
        public UserInfo textures { get; set; }
        public UserInfo SKIN { get; set; }
        public string url { get; set; }
    }

    class SkinGrabberException : Exception {
        public SkinGrabberException(string message) : base(message) { User = ""; }
        public SkinGrabberException(string message, string user) : base(message)
        {
            User = user;
        }

        public string User { get; set; }

        public void Print(Twitch.ReplySender reply)
        {
            reply.Invoke("💢 " + Message);
            if (string.IsNullOrEmpty(User)) App.Error($"[SkinGrabber] When download: '{Message}");
            else App.Error($"[SkinGrabber] When download {User}'s skin: '{Message}");
        }
    }
}
