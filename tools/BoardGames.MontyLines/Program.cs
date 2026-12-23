using BoardGames.App.Core.Quiz;

Console.OutputEncoding = new System.Text.UTF8Encoding(false);
foreach (var line in OnionScript.AllAloud()) Console.WriteLine($"{OnionScript.ClipOf(line)}\t{line}");
