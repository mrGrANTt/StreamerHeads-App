using Newtonsoft.Json;
using System.Collections.ObjectModel;
using System.IO;

namespace StreamerHeads.UI
{
    public class CommandEntryController
    {
        private static string COMMANDS_PATH = Path.Combine(AppContext.BaseDirectory, "commands.json");
        private static string DEFAULT_COMMANDS = "[{\"Aliases\":\"new_command nk test\",\"Action\":\"Test message\"},{\"Aliases\":\"skin скин sk\",\"Action\":\":skin\"}]";

        public static void Save(ObservableCollection<CommandEntry> commands)
        {
            string json = JsonConvert.SerializeObject(commands);
            try
            {
                if (!File.Exists(COMMANDS_PATH)) File.CreateText(COMMANDS_PATH).Close(); ;
                File.WriteAllText(COMMANDS_PATH, json);
                App.Success($"Commands file success saved to: {COMMANDS_PATH}");
            }
            catch (Exception e)
            {
                App.Error("Some exception while save commands. Please check that files saved correct or save your config manual:");
                App.Error($"\t{json}");
                App.Error($"Exception message: {e.Message}");
            }
        }

        public static ObservableCollection<CommandEntry> Load()
        {
            try {
                string json = File.Exists(COMMANDS_PATH) ? File.ReadAllText(COMMANDS_PATH) : DEFAULT_COMMANDS;
                if (json == null) throw new Exception($"Cant load commands file: {COMMANDS_PATH}");
                ObservableCollection<CommandEntry> res = JsonConvert.DeserializeObject<ObservableCollection<CommandEntry>>(json);
                if (res == null) throw new Exception($"Cant deserialize commands file content:\n {json}");
                App.Success($"Commands config success loaded from: {COMMANDS_PATH}");
                return res;
            } catch (Exception e)
            {
                App.Error($"Exception on loads commands: {e.Message}");
                return new ObservableCollection<CommandEntry>();
            }
        }
    }
    public class CommandEntry
    {
        private static int ID_COUNTER = 0;


        [JsonIgnore]
        public int Id { get; set; } = ID_COUNTER++;
        public string Aliases { get; set; } = "";
        public string Action { get; set; } = "";

        public override string ToString()
        {
            return $"(#{Id}) {Aliases} = {Action}";
        }

        public override bool Equals(object? obj)
        {
            if (obj == null || obj is not CommandEntryController) return false;
            return ((CommandEntry) obj).Id == Id;
        }

        public override int GetHashCode()
        {
            return Id.GetHashCode();
        }
    }
}
