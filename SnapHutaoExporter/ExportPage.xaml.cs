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

public partial class ExportPage : Page
{



    private Dictionary<int, GenshinWikiItem> genshinWiki;


    private HttpClient httpClient;


    public ExportPage()
    {
        InitializeComponent();
        httpClient = new HttpClient(new HttpClientHandler { AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate });
        try
        {
            string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), @"Hutao\Userdata.db");
            if (File.Exists(path))
            {
                TextBlock_UserdataPath.Text = path;
                TextBlock_OutputFolder.Text = Path.GetDirectoryName(path);
                Button_StartExport.IsEnabled = true;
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



    private void Hyperlink_UIGF_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            e.Handled = true;
            Process.Start(new ProcessStartInfo
            {
                FileName = "https://uigf.org/zh/standards/uigf.html",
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
                TextBlock_OutputFolder.Text = Path.GetDirectoryName(dialog.FileName);
                Button_StartExport.IsEnabled = true;
            }
        }
        catch { }
    }



    private void Button_SelectOutput_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dialog = new FolderBrowserDialog();
            var result = dialog.ShowDialog();
            if (result is DialogResult.OK)
            {
                TextBlock_OutputFolder.Text = dialog.SelectedPath;
                Button_StartExport.IsEnabled = true;
            }
        }
        catch { }
    }



    private async void Button_StartExport_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string userdata = TextBlock_UserdataPath.Text;
            if (!File.Exists(userdata))
            {
                Button_StartExport.IsEnabled = false;
                System.Windows.MessageBox.Show("Userdata.db 文件不存在！");
                return;
            }
            string outputFolder = TextBlock_OutputFolder.Text;
            if (!Directory.Exists(outputFolder))
            {
                Button_StartExport.IsEnabled = false;
                System.Windows.MessageBox.Show("输出文件夹不存在！");
                return;
            }

            ProgressRing_ExportData.Visibility = Visibility.Visible;
            Button_Back.IsEnabled = false;

            using var dapper = new SqliteConnection($"DataSource=\"{userdata}\";");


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


            var list = dapper.Query<UIGFGachaLogItem>("SELECT Uid, GachaType, Id, ItemId, Time FROM gacha_archives ga left join gacha_items gi where ga.InnerId = gi.ArchiveId;").ToList();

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
            var json = JsonSerializer.SerializeToUtf8Bytes(uigf4, jsonOptions);

            string gachaOutputPath = Path.Combine(outputFolder, $"SnapHutao_GachaExporter_{DateTime.Now:yyyyMMdd_HHmmss}.json");
            File.WriteAllBytes(gachaOutputPath, json);


            var abyss = dapper.Query<GameRecordItem>("SELECT Uid, ScheduleId, SpiralAbyss AS InterData FROM spiral_abysses;").ToList();
            if (abyss.Count > 0)
            {
                foreach (var item in abyss)
                {
                    var info = JsonSerializer.Deserialize<SpiralAbyssInfo>(item.InterData);
                    info.Uid = item.Uid;
                    item.Data = info;
                }
                File.WriteAllBytes(Path.Combine(outputFolder, $"SnapHutao_SpiralAbyss_{DateTime.Now:yyyyMMdd_HHmmss}.json"), JsonSerializer.SerializeToUtf8Bytes(abyss, jsonOptions));
            }

            var combats = dapper.Query<GameRecordItem>("SELECT Uid, ScheduleId, RoleCombatData AS InterData FROM role_combats;").ToList();
            if (combats.Count > 0)
            {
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
                    item.Data = info;
                }
                File.WriteAllBytes(Path.Combine(outputFolder, $"SnapHutao_RoleCombat_{DateTime.Now:yyyyMMdd_HHmmss}.json"), JsonSerializer.SerializeToUtf8Bytes(combats, jsonOptions));
            }

            var challenges = dapper.Query<GameRecordItem>("SELECT Uid, ScheduleId, HardChallengeData AS InterData FROM hard_challenges;").ToList();
            if (challenges.Count > 0)
            {
                foreach (var item in challenges)
                {
                    var info = JsonSerializer.Deserialize<StygianOnslaughtInfo>(item.InterData);
                    info.Uid = item.Uid;
                    info.ScheduleId = info.Schedule.ScheduleId;
                    info.StartDateTime = info.Schedule.StartDateTime;
                    info.EndDateTime = info.Schedule.EndDateTime;
                    info.Difficulty = info.SinglePlayer.Best?.Difficulty ?? 0;
                    info.Second = info.SinglePlayer.Best?.Seconds ?? 0;
                    item.Data = info;
                }
                File.WriteAllBytes(Path.Combine(outputFolder, $"SnapHutao_HardChallenge_{DateTime.Now:yyyyMMdd_HHmmss}.json"), JsonSerializer.SerializeToUtf8Bytes(challenges, jsonOptions));
            }



            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"/select,\"{gachaOutputPath}\"",
                UseShellExecute = true,
            });

            TextBlock_Info.Foreground = new SolidColorBrush(Colors.LightGreen);
            TextBlock_Info.Text = $"导出成功！抽卡记录 {list.Count} 条，深境螺旋 {abyss.Count} 条，真境剧诗 {combats.Count} 条，幽境危战 {challenges.Count} 条。";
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
            ProgressRing_ExportData.Visibility = Visibility.Collapsed;
            Button_Back.IsEnabled = true;
        }
    }






}
