using Dapper;
using Microsoft.Data.Sqlite;
using Starward.Core.GameRecord.Genshin.ImaginariumTheater;
using Starward.Core.GameRecord.Genshin.SpiralAbyss;
using Starward.Core.GameRecord.Genshin.StygianOnslaught;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace SnapHutaoExporter;

public partial class MigratePage : Page
{


    private Dictionary<int, GenshinWikiItem> genshinWiki;


    private HttpClient httpClient;


    public MigratePage()
    {
        InitializeComponent();
        httpClient = new HttpClient(new HttpClientHandler { AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate });
        try
        {
            string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), @"Hutao\Userdata.db");
            if (File.Exists(path))
            {
                TextBlock_UserdataPath.Text = path;
            }
        }
        catch { }
    }



    private async void Page_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            var result = await httpClient.GetStringAsync("https://api-takumi.mihoyo.com/event/platsimulator/config?gids=2&game=hk4e");
            var wrapper = JsonSerializer.Deserialize<GenshinWikiWrapper>(result);
            genshinWiki = new Dictionary<int, GenshinWikiItem>();
            if (wrapper != null && wrapper.RetCode == 0)
            {
                foreach (var item in wrapper.Data.Avatars)
                {
                    genshinWiki[item.Id] = item;
                }
                foreach (var item in wrapper.Data.Weapons)
                {
                    genshinWiki[item.Id] = item;
                }
            }
        }
        catch { }
    }



    private void Button_Back_Click(object sender, RoutedEventArgs e)
    {
        MainWindow.Current.GoBack();
    }


    private void Hyperlink_Starward_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            e.Handled = true;
            Process.Start(new ProcessStartInfo
            {
                FileName = "https://github.com/Scighost/Starward",
                UseShellExecute = true,
            });
        }
        catch { }
    }


    private void Button_SelectFile_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dialog = new OpenFileDialog();
            var result = dialog.ShowDialog();
            if (result is DialogResult.OK)
            {
                TextBlock_UserdataPath.Text = dialog.FileName;
                if (File.Exists(TextBlock_StarwardDataFile.Text))
                {
                    Button_StartMigrate.IsEnabled = true;
                }
            }
        }
        catch { }
    }


    private void Button_StarwardDataFile_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dialog = new OpenFileDialog();
            var result = dialog.ShowDialog();
            if (result is DialogResult.OK)
            {
                TextBlock_StarwardDataFile.Text = dialog.FileName;
                if (File.Exists(TextBlock_UserdataPath.Text))
                {
                    Button_StartMigrate.IsEnabled = true;
                }
            }
        }
        catch { }
    }



    private async void Button_StartMigrate_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string userdata = TextBlock_UserdataPath.Text;
            if (!File.Exists(userdata))
            {
                Button_StartMigrate.IsEnabled = false;
                System.Windows.MessageBox.Show("Userdata.db 文件不存在！");
                return;
            }
            string starwardFile = TextBlock_StarwardDataFile.Text;
            if (!File.Exists(starwardFile))
            {
                Button_StartMigrate.IsEnabled = false;
                System.Windows.MessageBox.Show("StarwardDatabase.db 文件不存在！");
                return;
            }

            ProgressRing_MigrateData.Visibility = Visibility.Visible;
            Button_Back.IsEnabled = false;
            bool ignore = RadioButton_Ignore.IsChecked ?? false;

            using var userdataDapper = new SqliteConnection($"DataSource=\"{userdata}\";");
            using var starwardDapper = new SqliteConnection($"DataSource=\"{starwardFile}\";");
            starwardDapper.Open();

            int version = starwardDapper.QueryFirstOrDefault<int>("PRAGMA USER_VERSION;");
            if (version < 17)
            {
                System.Windows.MessageBox.Show("StarwardDatabase.db 数据库版本过低，请升级到最新版。");
                return;
            }


            var jsonOptions = new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

            if (genshinWiki is null)
            {
                var result = await httpClient.GetStringAsync("https://api-takumi.mihoyo.com/event/platsimulator/config?gids=2&game=hk4e");
                var wrapper = JsonSerializer.Deserialize<GenshinWikiWrapper>(result);
                genshinWiki = new Dictionary<int, GenshinWikiItem>();
                if (wrapper != null && wrapper.RetCode == 0)
                {
                    foreach (var item in wrapper.Data.Avatars)
                    {
                        genshinWiki[item.Id] = item;
                    }
                    foreach (var item in wrapper.Data.Weapons)
                    {
                        genshinWiki[item.Id] = item;
                    }
                }
            }



            var list = userdataDapper.Query<UIGFGachaLogItem>("SELECT Uid, GachaType, Id, ItemId, Time FROM gacha_archives ga left join gacha_items gi where ga.InnerId = gi.ArchiveId;").ToList();

            foreach (var item in list)
            {
                if (genshinWiki.TryGetValue(item.ItemId, out var wikiItem))
                {
                    item.Name = wikiItem.Name;
                    item.RankType = wikiItem.Level;
                }
                item.ItemType = item.ItemId > 100000 ? "武器" : "角色";
                item.Count = 1;
                item.Lang = "zh-cn";
                item.UIGFGachaType = item.GachaType switch
                {
                    400 => 301,
                    _ => item.GachaType
                };
                item.Time = item.Time.ToOffset(TimeSpan.FromHours(item.Uid.ToString()[0] switch
                {
                    '6' => -5,
                    '7' => 1,
                    _ => 8
                }));
            }

            var uigf4 = new UIGF4File();
            uigf4.hk4eGachaArchives = list.GroupBy(x => x.Uid).Select(x => new UIGF4GachaArchive
            {
                Uid = x.Key,
                Timezone = x.Key.ToString()[0] switch
                {
                    '6' => -5,
                    '7' => 1,
                    _ => 8
                },
                Lang = "zh-cn",
                List = x.ToList(),
            }).ToList();



            int gachaCount = 0;
            if (ignore)
            {
                using var t = starwardDapper.BeginTransaction();
                gachaCount = starwardDapper.Execute($"""
                    INSERT OR IGNORE INTO GenshinGachaItem (Uid, Id, Name, Time, ItemId, ItemType, RankType, GachaType, Count, Lang)
                    VALUES (@Uid, @Id, @Name, @LocalTime, @ItemId, @ItemType, @RankType, @GachaType, @Count, @Lang);
                    """, list, t);
                t.Commit();
            }
            else
            {
                using var t = starwardDapper.BeginTransaction();
                gachaCount = starwardDapper.Execute($"""
                    INSERT OR REPLACE INTO GenshinGachaItem (Uid, Id, Name, Time, ItemId, ItemType, RankType, GachaType, Count, Lang)
                    VALUES (@Uid, @Id, @Name, @LocalTime, @ItemId, @ItemType, @RankType, @GachaType, @Count, @Lang);
                    """, list, t);
                t.Commit();
            }


            int abyssCount = 0;
            var abyss = userdataDapper.Query<GameRecordItem>("SELECT Uid, ScheduleId, SpiralAbyss AS InterData FROM spiral_abysses;").ToList();
            if (abyss.Count > 0)
            {
                var items = new List<object>();
                foreach (var item in abyss)
                {
                    var info = JsonSerializer.Deserialize<SpiralAbyssInfo>(item.InterData);
                    info.Uid = item.Uid;
                    items.Add(new
                    {
                        info.Uid,
                        info.ScheduleId,
                        info.StartTime,
                        info.EndTime,
                        info.TotalBattleCount,
                        info.TotalWinCount,
                        info.MaxFloor,
                        info.TotalStar,
                        Value = JsonSerializer.Serialize(info, jsonOptions),
                    });
                }
                if (ignore)
                {
                    using var t = starwardDapper.BeginTransaction();
                    abyssCount = starwardDapper.Execute($"""
                        INSERT OR IGNORE INTO GenshinSpiralAbyssInfo (Uid, ScheduleId, StartTime, EndTime, TotalBattleCount, TotalWinCount, MaxFloor, TotalStar, Value)
                        VALUES (@Uid, @ScheduleId, @StartTime, @EndTime, @TotalBattleCount, @TotalWinCount, @MaxFloor, @TotalStar, @Value);
                        """, items, t);
                    t.Commit();
                }
                else
                {
                    using var t = starwardDapper.BeginTransaction();
                    abyssCount = starwardDapper.Execute($"""
                        INSERT OR REPLACE INTO GenshinSpiralAbyssInfo (Uid, ScheduleId, StartTime, EndTime, TotalBattleCount, TotalWinCount, MaxFloor, TotalStar, Value)
                        VALUES (@Uid, @ScheduleId, @StartTime, @EndTime, @TotalBattleCount, @TotalWinCount, @MaxFloor, @TotalStar, @Value);
                        """, items, t);
                    t.Commit();
                }
            }


            int combatCount = 0;
            var combats = userdataDapper.Query<GameRecordItem>("SELECT Uid, ScheduleId, RoleCombatData AS InterData FROM role_combats;").ToList();
            if (combats.Count > 0)
            {
                var items = new List<object>();
                foreach (var item in combats)
                {
                    var info = JsonSerializer.Deserialize<ImaginariumTheaterInfo>(item.InterData);
                    info.Uid = item.Uid;
                    info.ScheduleId = info.Schedule.ScheduleId;
                    info.StartTime = info.Schedule.StartDateTime;
                    info.EndTime = info.Schedule.EndDateTime;
                    info.DifficultyId = info.Stat.DifficultyId;
                    info.MaxRoundId = info.Stat.MaxRoundId + info.Stat.TarotFinishedCnt;
                    info.Heraldry = info.Stat.Heraldry;
                    info.MedalNum = info.Stat.GetMedalRoundList.Count(x => x == 1);
                    items.Add(new
                    {
                        info.Uid,
                        info.ScheduleId,
                        info.StartTime,
                        info.EndTime,
                        info.DifficultyId,
                        info.MaxRoundId,
                        info.Heraldry,
                        info.MedalNum,
                        Value = JsonSerializer.Serialize(info, jsonOptions),
                    });
                }
                if (ignore)
                {
                    using var t = starwardDapper.BeginTransaction();
                    combatCount = starwardDapper.Execute($"""
                        INSERT OR IGNORE INTO GenshinImaginariumTheaterInfo (Uid, ScheduleId, StartTime, EndTime, DifficultyId, MaxRoundId, Heraldry, MedalNum, Value)
                        VALUES (@Uid, @ScheduleId, @StartTime, @EndTime, @DifficultyId, @MaxRoundId, @Heraldry, @MedalNum, @Value);
                    """, items, t);
                    t.Commit();
                }
                else
                {
                    using var t = starwardDapper.BeginTransaction();
                    combatCount = starwardDapper.Execute($"""
                        INSERT OR REPLACE INTO GenshinImaginariumTheaterInfo (Uid, ScheduleId, StartTime, EndTime, DifficultyId, MaxRoundId, Heraldry, MedalNum, Value)
                        VALUES (@Uid, @ScheduleId, @StartTime, @EndTime, @DifficultyId, @MaxRoundId, @Heraldry, @MedalNum, @Value);
                    """, items, t);
                    t.Commit();
                }
            }


            int challengeCount = 0;
            var challenges = userdataDapper.Query<GameRecordItem>("SELECT Uid, ScheduleId, HardChallengeData AS InterData FROM hard_challenges;").ToList();
            if (challenges.Count > 0)
            {
                var items = new List<object>();
                foreach (var item in challenges)
                {
                    var info = JsonSerializer.Deserialize<StygianOnslaughtInfo>(item.InterData);
                    info.Uid = item.Uid;
                    info.ScheduleId = info.Schedule.ScheduleId;
                    info.StartDateTime = info.Schedule.StartDateTime;
                    info.EndDateTime = info.Schedule.EndDateTime;
                    info.Difficulty = info.SinglePlayer.Best?.Difficulty ?? 0;
                    info.Second = info.SinglePlayer.Best?.Seconds ?? 0;
                    items.Add(new
                    {
                        info.Uid,
                        info.ScheduleId,
                        info.StartDateTime,
                        info.EndDateTime,
                        info.Difficulty,
                        info.Second,
                        Value = JsonSerializer.Serialize(info, jsonOptions),
                    });
                }
                if (ignore)
                {
                    using var t = starwardDapper.BeginTransaction();
                    challengeCount = starwardDapper.Execute($"""
                        INSERT OR IGNORE INTO GenshinStygianOnslaughtInfo (Uid, ScheduleId, StartDateTime, EndDateTime, Difficulty, Second, Value)
                        VALUES (@Uid, @ScheduleId, @StartDateTime, @EndDateTime, @Difficulty, @Second, @Value);
                    """, items, t);
                    t.Commit();
                }
                else
                {
                    using var t = starwardDapper.BeginTransaction();
                    challengeCount = starwardDapper.Execute($"""
                        INSERT OR REPLACE INTO GenshinStygianOnslaughtInfo (Uid, ScheduleId, StartDateTime, EndDateTime, Difficulty, Second, Value)
                        VALUES (@Uid, @ScheduleId, @StartDateTime, @EndDateTime, @Difficulty, @Second, @Value);
                    """, items, t);
                    t.Commit();
                }
            }

            TextBlock_Info.Foreground = new SolidColorBrush(Colors.LightGreen);
            TextBlock_Info.Text = $"迁移成功！抽卡记录 {gachaCount}/{list.Count} 条，深境螺旋 {abyssCount}/{abyss.Count} 条，真境剧诗 {combatCount}/{combats.Count} 条，幽境危战 {challengeCount}/{challenges.Count} 条。";
        }
        catch (Exception ex)
        {
            TextBlock_Info.Foreground = new SolidColorBrush(Colors.LightYellow);
            TextBlock_Info.Text = $"""
                遇到了问题：
                {ex.Message}
                """;
        }
        finally
        {
            ProgressRing_MigrateData.Visibility = Visibility.Collapsed;
            Button_Back.IsEnabled = true;
        }
    }


}
