using Newtonsoft.Json;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Png;
using System.Drawing;
using System.IO;
using System.Net.Http;
using System.Text;
using Image = System.Drawing.Image;
using Rectangle = System.Drawing.Rectangle;


namespace StreamerHeads.Skins
{
    internal class SkinsGrabber
    {
        // === PUBLIC ===============================================================

        public static void Init()
        {
            App.Log($"\t| Temp path: {TEMP_SKINS_DIR}");
            App.Log($"\t| Heads saving path: {HEADS_SKINS_DIR}");
            httpClient.MaxResponseContentBufferSize = 5 * 1024;
            httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
            App.Success("\t| SkinGrabber inited!");
        }
        public static void SkinCommandHandle(string user, List<string> args, Twitch.ReplaySender reply) {
            App.Log($"[SkinGrabber] {user}'s command handled by SkinGrabber");
            new Task(async () =>
            {
                string? url = "";
                foreach (string s in args) url += s;
                url = new string(url.Where(c => PERMISHED_CHARS.Contains(c)).ToArray());
                //url.Trim("qwertyuiopasdfghjklzxcvbnmQWERTYUIOPASDFGHJKLZXCVBNM_1234567890:/.\\ ").ToString();
                App.Log($"[SkinGrabber] Cleared command arguments are: '{url}'");

                if (!string.IsNullOrEmpty(url))
                    if (!await addSkin(user, url, reply)) return;
                else if (!File.Exists(Path.Combine(HEADS_SKINS_DIR, $"{user}0.png")))
                    if (!await addSkin(user, string.Empty, reply)) return;
            App.SendSkin(user, reply);
            }).Start();
        }



        // === PRIVATE ==============================================================

        private static string PERMISHED_CHARS = "qwertyuiopasdfghjklzxcvbnmQWERTYUIOPASDFGHJKLZXCVBNM_1234567890:/.\\ ";
        private static int ALTERNATIVE_NUMBER = 0;
        private static string TEMP_SKINS_DIR = Path.Combine(Path.GetTempPath(), "StreamerHeads");
        private static string HEADS_SKINS_DIR = Path.Combine(AppContext.BaseDirectory, "wwwroot", "heads");
        private static readonly HttpClient httpClient = new HttpClient();

        private static async Task<bool> addSkin(string user, string skin, Twitch.ReplaySender reply)
        {
            string skinImg = skin switch
            {
                _ when string.IsNullOrEmpty(skin) => await grabbDefaultSkin(skin),
                _ when skin.Contains("clovi.ru") => await grabbSkinByClovi(skin),
                _ when skin.Contains("namemc.com") => await grabbSkinByNameMC(skin),
                _ => await grabbSkinByUsername(skin)
            };

            if (skinImg.StartsWith("💢 "))
            {
                reply.Invoke(skinImg);
                App.Error($"[SkinGrabber] When download {user}'s skin: '{skinImg}");
                return false;
            }
            App.Success($"[SkinGrabber] {user}'s skin ('{skin}' , '{skinImg}') downloaded!");

            try
            {
                if (!Directory.Exists(HEADS_SKINS_DIR)) Directory.CreateDirectory(HEADS_SKINS_DIR);
                Image image = Image.FromFile(skinImg);
                cropImage(image, new Rectangle(8, 8, 8, 8)).Save(Path.Combine(HEADS_SKINS_DIR, $"{user}0.png"));
                cropImage(image, new Rectangle(40, 8, 8, 8)).Save(Path.Combine(HEADS_SKINS_DIR, $"{user}1.png"));
                App.Success($"[SkinGrabber] {user}'s skin successful croped!");
            }
            catch (Exception)
            {
                App.Error($"[SkinGrabber] Ecceprion when croping {user}'s skin!");
                reply.Invoke("💢 Произошла ошибка при обработке скина. Попробуйте ещё раз!");
                return false;
            }
            return true;
        }

        private static Image cropImage(Image img, Rectangle cropArea)
        {
            Bitmap bmpImage = new Bitmap(img);
            Bitmap bmpCrop = bmpImage.Clone(cropArea, bmpImage.PixelFormat);
            return bmpCrop;
        }
        private static async Task<string> grabbDefaultSkin(string name)
        {
            return await getFileFromWeb("https://assets.mojang.com/SkinTemplates/steve.png");
        }

        private static async Task<string> grabbSkinByUsername(string name)
        {
            App.Log($"[SkinGrabber] Grabbing skin from {name} account");
            try
            {
                UserInfo? uuid = await httpClient.GetFromJsonAsync<UserInfo>($"https://api.mojang.com/users/profiles/minecraft/{name}");
                if (uuid == null || uuid.id == null)
                    throw new Exception("💢 Не удаеться найти UUID этого аккаунта в библиотеке Mojang, проверьте корректность введенных данных");
                App.Log($"[SkinGrabber] Account {name} uuid '{uuid.id}'");

                UserInfo? userInfo = await httpClient.GetFromJsonAsync<UserInfo>($"https://sessionserver.mojang.com/session/minecraft/profile/{uuid.id}");
                if (userInfo == null ||
                    userInfo.properties.Count == 0 ||
                    string.IsNullOrEmpty(userInfo.properties[0].value))
                    throw new Exception("💢 Не удаеться обработать информацию об аккаунте в библиотеке Mojang, проверьте корректность введенных данных");
                App.Log($"[SkinGrabber] {name}'s skin data downloaded!");

                byte[] blob = Convert.FromBase64String(userInfo.properties[0].value);
                string json = Encoding.UTF8.GetString(blob);
                UserInfo? skinInfo = JsonConvert.DeserializeObject<UserInfo>(json);

                if (skinInfo == null ||
                    skinInfo.textures == null ||
                    skinInfo.textures.SKIN == null ||
                    string.IsNullOrEmpty(skinInfo.textures.SKIN.url))
                    throw new Exception("💢 Не удалось найти этот скин в библиотеке Mojang, проверьте корректность введенных данных");
                return await getFileFromWeb(skinInfo.textures.SKIN.url);
            }
            catch (HttpRequestException ex) 
            {
                if (ex.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
                {
                    await Task.Delay(500);
                    return await grabbSkinByUsername(name);
                }
                if (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
                    return "💢 Не удолось найти аккаунт по указаным данным, проверьте корректность введенных данных";
                App.Error($"[SkinGrabber] Web exception: {ex.Message}");
                return $"💢 Необработаная веб ошибка: Status code {ex.StatusCode}";
            }
            catch (Exception ex)
            {
                if (ex.Message.StartsWith("💢 "))
                    return ex.Message;
                App.Error(ex.Message);
                return "💢 При обработке команды произошла непредвиденная ошибка. Попробуйте ещё раз!";
            }
        }

        private static async Task<string> grabbSkinByNameMC(string url)
        {
            App.Log($"[SkinGrabber] Grabbing skin from NameMC {url}");
            url = url.StartsWith("http") ? url : "https://" + url;
            string[] parts = url.Split('/');
            string p4 = parts[4];

            if (parts.Length != 5) return "💢 Ссылка введена некоректа! Это должна быть либо ссылка на профиль NameMC, либо ссылка на страницу скина c NameMC, либо на сам файл с NameMC";
            if (p4[p4.Length - 2] == '.') return await grabbSkinByUsername(p4.Substring(0, p4.Length - 3));

            url = "https://s.namemc.com/i/" + p4 + (p4.EndsWith(".png") ? "" : ".png");
            return await getFileFromWeb(url); ;
        }

        private static async Task<string> grabbSkinByClovi(string url)
        {
            App.Log($"[SkinGrabber] Grabbing skin from clovi {url}");
            if (url.Contains("clovi.ru/api/file/"))
            {
                string[] parts = url.Split('/');
                url = "https://clovi.ru/api/file/" + parts[parts.Length - 1];

                string temp_file_name = await getFileFromWeb(url);
                if (temp_file_name.StartsWith("💢 ")) return temp_file_name;
                ImageInfo info = SixLabors.ImageSharp.Image.Identify(temp_file_name);
                IImageFormat? format = info.Metadata.DecodedImageFormat;

                if (info != null && format != null
                       && format == PngFormat.Instance
                       && info.Width == 64
                       && info.Height == 64)
                    return temp_file_name;
                return "💢 Формат предоставленого файла некоректен! Это должем быть файл 64 на 64 формата png";
            }
            return "💢 Ссылка введена некоректа! Это должна быть ссылка на файл формата clovi.ru/api/file/";
        }

        private static async Task<string> getFileFromWeb(string url)
        {
            if (!Directory.Exists(TEMP_SKINS_DIR)) Directory.CreateDirectory(TEMP_SKINS_DIR);
            string temp_file_name = Path.Combine(TEMP_SKINS_DIR, "player_skin_temp" + (ALTERNATIVE_NUMBER++) + ".png");
            App.Log($"[SkinGrabber] Try to download '{url}' as '{temp_file_name}'");
            try
            {
                await asyncDownloadFile(temp_file_name, url);
            } catch (Exception)
            {
                return "💢 Во время скачивания файла произошла ошибка, попробуй ещё раз";
            }

            return temp_file_name;
        }

        private static async Task asyncDownloadFile(string temp_file_name, string url)
        {
            byte[] fileBytes = await httpClient.GetByteArrayAsync(url);
            File.WriteAllBytes(temp_file_name, fileBytes);
        }
    }
    record UserInfo
    {
        public string id { get; set; }
        public List<UserInfo> properties { get; set; }
        public string value { get; set; }
        public UserInfo textures { get; set; }
        public UserInfo SKIN { get; set; }
        public string url { get; set; }
    }
}
