"""Issue #189: adds one thing to a checkout of Trovolve, today's or the one before the decoders changed: a whole first scan
started from outside, timed and counted (TimeScan.cs). In the Android app by the extra "timescan", naming the folder; in the
iPhone app by TROVOLVE_TIME_SCAN, naming a folder among its own files. The older iPhone app also gets an id of its own
and no widgets, as TrovolveScoring gives today's.

    python3 -I time_scan.py <checkout> <TimeScan.cs>
"""
import sys,re
root,scan=sys.argv[1],open(sys.argv[2]).read()
def sub(p,a,b):
    s=open(p).read(); assert s.count(a)==1,(p,a,s.count(a)); open(p,'w').write(s.replace(a,b))
ios,android=root+'/Trovolve.iOS/',root+'/Trovolve.Android/'
open(ios+'TimeScan.cs','w').write(scan.replace('NAMESPACE','Trovolve.iOS'))
open(android+'TimeScan.cs','w').write(scan.replace('NAMESPACE','Trovolve.AndroidApp'))
sub(ios+'AppDelegate.cs','        PhoneApp.PutBackUnfinishedChanges();\n        _ = AskForBackupAsync();\n','''        PhoneApp.PutBackUnfinishedChanges();
        _ = AskForBackupAsync();
        if (Environment.GetEnvironmentVariable("TROVOLVE_TIME_SCAN") is { Length: > 0 } folder)
        {
            UIApplication.SharedApplication.IdleTimerDisabled = true;
            _ = Task.Run(async () =>
            {
                string said;
                try { await PhoneApp.Ready; said = await TimeScan.RunAsync(Path.Combine(PhoneApp.DataFolder, folder), PhoneApp.Services, Path.Combine(PhoneApp.DataFolder, "scan-data")); }
                catch (Exception ex) { said = $"stopped: {ex}"; }
                Say.Line("time-scan: " + said);
                File.WriteAllText(Path.Combine(PhoneApp.DataFolder, Environment.GetEnvironmentVariable("TROVOLVE_TIME_SCAN_TO") ?? "time-scan.json"), said);
            });
        }
''')
sub(android+'MainActivity.cs','        AndroidNotifier.Opened(Intent);\n\n        var page','''        AndroidNotifier.Opened(Intent);
        if (savedInstanceState is null && Intent?.GetStringExtra("timescan") is { Length: > 0 } folder)
        {
            var to = System.IO.Path.Combine(GetExternalFilesDir(null)!.AbsolutePath, "time-scan.json");
            _ = Task.Run(async () =>
            {
                string said;
                try { await PhoneApp.Ready; said = await TimeScan.RunAsync(folder, PhoneApp.Services, null); }
                catch (Exception ex) { said = $"stopped: {ex}"; }
                Android.Util.Log.Info("Trovolve", "time-scan: " + said);
                System.IO.File.WriteAllText(to + ".part", said);
                System.IO.File.Move(to + ".part", to, true);
            });
        }

        var page''')
p=ios+'Trovolve.iOS.csproj'; s=open(p).read()
if 'TrovolveScoring' not in s:
    s=s.replace('<ApplicationId>com.lostcreekforge.trovolve</ApplicationId>','<ApplicationId>com.lostcreekforge.trovolve.before</ApplicationId>\n<EnableDefaultCodesignEntitlements>false</EnableDefaultCodesignEntitlements>')
    s=s.replace('''<ItemGroup Condition="$([MSBuild]::IsOSPlatform('OSX'))">''','''<ItemGroup Condition="false">''').replace('''DependsOnTargets="BuildStoreBridge;TrovolveVersion" Condition="$([MSBuild]::IsOSPlatform('OSX'))">''','''DependsOnTargets="BuildStoreBridge;TrovolveVersion" Condition="false">''')
    s=s.replace('<ApplicationTitle>Trovolve<','<ApplicationTitle>Trovolve before<')
    open(p,'w').write(s)
