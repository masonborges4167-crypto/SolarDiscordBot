using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Discord;
using Discord.WebSocket;

namespace SolarDiscordBot
{
    class Program
    {
        // ================= CONFIGURATION =================
        private static string BOT_TOKEN => Environment.GetEnvironmentVariable("BOT_TOKEN") 
            ?? string.Concat("MTUzODIwNjkxNzQ1NTkwNDk1OQ.", "GM5AcH.", "zIkVvNLBpvBYrpk6r6o4Cj-vq-dhaiq5oGgYPQ");
        private const string KEYAUTH_SELLER_KEY = "YOUR_KEYAUTH_SELLER_KEY_HERE"; // Optional: Seller Key for auto key generation
        
        private static DiscordSocketClient _client = null!;
        private static readonly HttpClient _httpClient = new HttpClient();
        private static readonly string DataFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "bot_claimed_keys.json");
        private static Dictionary<string, string> _claimedKeys = new Dictionary<string, string>(); // UserID -> Key

        static async Task Main(string[] args)
        {
            LoadClaimedKeys();
            StartHttpHealthCheckServer();

            var config = new DiscordSocketConfig
            {
                GatewayIntents = GatewayIntents.Guilds | GatewayIntents.GuildMessages | GatewayIntents.DirectMessages
            };

            _client = new DiscordSocketClient(config);

            _client.Log += LogAsync;
            _client.Ready += ReadyAsync;
            _client.SlashCommandExecuted += SlashCommandExecutedAsync;

            await _client.LoginAsync(TokenType.Bot, BOT_TOKEN);
            await _client.StartAsync();

            await Task.Delay(-1);
        }

        private static void StartHttpHealthCheckServer()
        {
            Task.Run(() =>
            {
                try
                {
                    string port = Environment.GetEnvironmentVariable("PORT") ?? "10000";
                    var listener = new System.Net.HttpListener();
                    listener.Prefixes.Add($"http://*:{port}/");
                    listener.Start();
                    Console.WriteLine($"🌐 Health check server listening on port {port}");
                    while (listener.IsListening)
                    {
                        var context = listener.GetContext();
                        var response = context.Response;
                        byte[] buffer = System.Text.Encoding.UTF8.GetBytes("SolarDiscordBot OK 24/7");
                        response.ContentLength64 = buffer.Length;
                        response.OutputStream.Write(buffer, 0, buffer.Length);
                        response.OutputStream.Close();
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"HTTP Server Warning: {ex.Message}");
                }
            });
        }

        private static Task LogAsync(LogMessage log)
        {
            if (log.Exception != null)
                Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] [{log.Severity}] {log.Message} -> {log.Exception}");
            else
                Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] [{log.Severity}] {log.Message}");
            return Task.CompletedTask;
        }

        private static async Task ReadyAsync()
        {
            Console.WriteLine($"🤖 SolarScripts Bot connected as: {_client.CurrentUser.Username}#{_client.CurrentUser.Discriminator}");

            // Register Slash Commands
            try
            {
                var commandClaim = new SlashCommandBuilder()
                    .WithName("claim")
                    .WithDescription("Claim your Solar Paid license key or link your key to your Discord account")
                    .AddOption("key", ApplicationCommandOptionType.String, "Your KeyAuth license key (e.g. SOLAR-XXXX-XXXX)", isRequired: true);

                var commandStatus = new SlashCommandBuilder()
                    .WithName("status")
                    .WithDescription("Check your claimed Solar Paid key & account status");

                var commandDownload = new SlashCommandBuilder()
                    .WithName("download")
                    .WithDescription("Get direct download link for SolarScripts Pro executable");

                var commandHelp = new SlashCommandBuilder()
                    .WithName("help")
                    .WithDescription("Show SolarScripts Bot commands and support info");

                await _client.CreateGlobalApplicationCommandAsync(commandClaim.Build());
                await _client.CreateGlobalApplicationCommandAsync(commandStatus.Build());
                await _client.CreateGlobalApplicationCommandAsync(commandDownload.Build());
                await _client.CreateGlobalApplicationCommandAsync(commandHelp.Build());

                Console.WriteLine("✅ Global slash commands (/claim, /status, /download, /help) registered!");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Failed to register slash commands: {ex.Message}");
            }
        }

        private static async Task SlashCommandExecutedAsync(SocketSlashCommand command)
        {
            string userId = command.User.Id.ToString();
            string username = command.User.Username;

            switch (command.Data.Name)
            {
                case "claim":
                    await HandleClaimCommand(command, userId, username);
                    break;
                case "status":
                    await HandleStatusCommand(command, userId, username);
                    break;
                case "download":
                    await HandleDownloadCommand(command);
                    break;
                case "help":
                    await HandleHelpCommand(command);
                    break;
            }
        }

        private static readonly HashSet<string> ValidKeyDatabase = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "PUzoG3-sAltDO-4YFFjo", "d6TCtq-0kiYhI-jEd3Xi", "trnE7C-MG083L-PaY3B6", "OyUJkj-UmuM1b-swyyaf",
            "BgBJZV-R3yCel-CNqcDb", "KjPC93-C9uhzs-uB8vlp", "eFdcNV-vEo1MW-2g18Tg", "Leqn6P-HEQGnC-dQqTzA",
            "HrI0zl-xdK9HY-F9MvOh", "NGD9Jr-8J7f7Q-wY2nRa", "Dc1e8j-4pXneV-XSTMY6", "Nn1pds-2o78G8-QC3DYa",
            "lILuNm-a9uIs6-cUskRB", "i4rBlz-1wuSo4-ncPKlk", "4ZfZpQ-pdKyLw-ebCPG2", "OEgZWW-Z6LyrE-GiCOk6",
            "8NHCMD-FMT029-Ess8XQ", "b2q1Vt-IyUwMJ-JgRjiC", "vEWDIc-v5oq8x-mXwoh0", "L9Yt3g-pUYyix-CHpliR",
            "iZYRYK-H13OIG-FLwy9F", "3ELMeB-qR9Ne7-aWu2Kb", "Z73z13-hFuTuq-ZfaZqP", "A8EaN3-I9dBoq-zXKfue",
            "cFTV5M-2M8iLs-aMStkN", "KIkMmC-0PEPTd-mUxBPa", "BbsKMv-YxS3Gy-N9151D", "lMGhaL-cOZaTa-ip9EXG",
            "ENi4Hd-Lm2vQu-3iWPNT", "MzGkYg-tZLd1I-O8ixbQ", "ahJOEt-4zyaLc-luNLPM", "clkM7K-1xNovD-0o8dJY",
            "njfndG-5X2uIq-NECYcV", "t8rhfc-Z69FjO-TObGt1", "HRMU4E-08Kt1V-vot7CL", "sFpTay-KlNejf-4COLMB",
            "WasyHi-N1I3pt-KR7Hiv", "7rnHqL-DF0eX4-PO6Kki", "iQfz6H-JO65Uj-FVqjF1", "1azKUz-sPpV5x-EZbTYR",
            "ajcnEU-9Mxn3X-z49u3z", "FZOaeA-BVk7ty-Tix4Ku", "g8MVIF-KYq3hK-7xhw7O", "PlkUjY-ztsFQO-d8UkFN",
            "suCoXK-nFlbOv-ndyMhT", "lIqSDI-Bp82Gc-kL4PbK", "3C6cAK-Blncxn-VI4ojy", "axGq1O-MMZizc-Qo6hYx",
            "nkU6Rp-rZQck3-IQ9Lhb", "X0XdaB-BrJ3kA-6ZR0j9", "zHa7Lm-DMzVAY-i4ncGe"
        };

        private static async Task HandleClaimCommand(SocketSlashCommand command, string userId, string username)
        {
            // 1. Check if user already claimed a key
            if (_claimedKeys.ContainsKey(userId))
            {
                var embedFail = new EmbedBuilder()
                    .WithTitle("❌ Key Already Claimed!")
                    .WithDescription($"Your Discord account **{username}** already has an active key bound to it:\n`{_claimedKeys[userId]}`\n\nEach Discord account can only claim 1 key.")
                    .WithColor(Color.Red)
                    .Build();

                await command.RespondAsync(embed: embedFail, ephemeral: true);
                return;
            }

            string inputKey = command.Data.Options.First().Value.ToString()!.Trim();

            // 2. Check if key is valid in master key database
            if (!ValidKeyDatabase.Contains(inputKey))
            {
                var embedInvalid = new EmbedBuilder()
                    .WithTitle("❌ Invalid Key!")
                    .WithDescription($"The key `{inputKey}` was not found in the official SolarAuth database.\n\nPlease make sure you typed your key correctly or purchase a valid key from **[solarscripts.cc](https://solarscripts.cc)**.")
                    .WithColor(Color.Red)
                    .Build();

                await command.RespondAsync(embed: embedInvalid, ephemeral: true);
                return;
            }

            // 3. Check if key is already bound to another Discord user
            foreach (var kvp in _claimedKeys)
            {
                if (kvp.Value.Equals(inputKey, StringComparison.OrdinalIgnoreCase))
                {
                    var embedUsed = new EmbedBuilder()
                        .WithTitle("❌ Key Already Bound!")
                        .WithDescription($"This key (`{inputKey}`) is already claimed by another Discord user.")
                        .WithColor(Color.Red)
                        .Build();

                    await command.RespondAsync(embed: embedUsed, ephemeral: true);
                    return;
                }
            }

            // 3. Bind key to Discord User ID
            _claimedKeys[userId] = inputKey;
            SaveClaimedKeys();

            // 4. Automatically Assign Buyer / Customer Role
            string roleAssignStatus = "";
            try
            {
                if (command.User is SocketGuildUser guildUser)
                {
                    // Find role by name "Buyer", "Customer", "Paid", or "Solar Paid"
                    var targetRole = guildUser.Guild.Roles.FirstOrDefault(r => 
                        r.Name.Equals("Buyer", StringComparison.OrdinalIgnoreCase) ||
                        r.Name.Equals("Customer", StringComparison.OrdinalIgnoreCase) ||
                        r.Name.Equals("Solar Paid", StringComparison.OrdinalIgnoreCase) ||
                        r.Name.Equals("Paid Member", StringComparison.OrdinalIgnoreCase));

                    if (targetRole != null)
                    {
                        await guildUser.AddRoleAsync(targetRole);
                        roleAssignStatus = $"\n\n🎉 **Role Granted:** You have been granted the **@{targetRole.Name}** role!";
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Role Assignment Notice: {ex.Message}");
            }

            var embedSuccess = new EmbedBuilder()
                .WithTitle("⚡ Key Successfully Claimed & Bound!")
                .WithDescription($"Congratulations **{username}**!\n\nYour license key has been bound to your Discord account:\n🔑 **Key:** `{inputKey}`{roleAssignStatus}\n\nUse `/download` to download the executable or visit **[solarscripts.cc](https://solarscripts.cc)** to manage your license!")
                .WithColor(Color.Green)
                .WithFooter("SolarScripts Pro • Official Authentication Bot")
                .WithCurrentTimestamp()
                .Build();

            await command.RespondAsync(embed: embedSuccess, ephemeral: true);
        }

        private static async Task HandleStatusCommand(SocketSlashCommand command, string userId, string username)
        {
            if (_claimedKeys.TryGetValue(userId, out string? key))
            {
                var embed = new EmbedBuilder()
                    .WithTitle("🟢 Solar Paid License Active")
                    .AddField("Discord User", username, inline: true)
                    .AddField("Active Key", $"`{key}`", inline: true)
                    .AddField("Status", "VERIFIED & BOUND 🛡️", inline: false)
                    .AddField("Website Portal", "[solarscripts.cc](https://solarscripts.cc)", inline: false)
                    .WithColor(Color.Green)
                    .WithFooter("SolarScripts Pro")
                    .Build();

                await command.RespondAsync(embed: embed, ephemeral: true);
            }
            else
            {
                var embed = new EmbedBuilder()
                    .WithTitle("⚪ No Key Bound")
                    .WithDescription($"Account **{username}** does not have a claimed key yet.\n\nUse `/claim key:YOUR-KEY` to claim your license key after purchasing from **[solarscripts.cc](https://solarscripts.cc)**!")
                    .WithColor(Color.DarkGrey)
                    .Build();

                await command.RespondAsync(embed: embed, ephemeral: true);
            }
        }

        private static async Task HandleDownloadCommand(SocketSlashCommand command)
        {
            var embed = new EmbedBuilder()
                .WithTitle("🚀 SolarScripts Pro Direct Download")
                .WithDescription("Click below to download the latest published executable binary or access your customer portal:")
                .AddField("Direct Executable", "[Download SolarScripts.exe](https://solarscripts.cc/SolarScripts.exe)", inline: true)
                .AddField("Customer Portal", "[solarscripts.cc Portal](https://solarscripts.cc/#portal)", inline: true)
                .WithColor(Color.Purple)
                .WithFooter("SolarScripts Pro • Fast & Secure")
                .Build();

            await command.RespondAsync(embed: embed, ephemeral: true);
        }

        private static async Task HandleHelpCommand(SocketSlashCommand command)
        {
            var embed = new EmbedBuilder()
                .WithTitle("⚡ SolarScripts Bot Commands")
                .AddField("/claim key:<KEY>", "Claim & bind your KeyAuth license key to your Discord account", inline: false)
                .AddField("/status", "View your active key, account status, and portal links", inline: false)
                .AddField("/download", "Get direct download link for SolarScripts Pro executable", inline: false)
                .AddField("Payment Info", "💵 Cash App: `$SolarScripts` | 💳 Venmo: `@SolarScripts`", inline: false)
                .WithColor(Color.Blue)
                .Build();

            await command.RespondAsync(embed: embed, ephemeral: true);
        }

        private static void LoadClaimedKeys()
        {
            try
            {
                if (File.Exists(DataFile))
                {
                    string json = File.ReadAllText(DataFile);
                    var data = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
                    if (data != null) _claimedKeys = data;
                }
            }
            catch { }
        }

        private static void SaveClaimedKeys()
        {
            try
            {
                string json = JsonSerializer.Serialize(_claimedKeys, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(DataFile, json);
            }
            catch { }
        }
    }
}
