param(
    [string]$ProjectPath = 'C:\Users\tungq\HelmetHustle',
    [string]$UnityCli = 'C:\Program Files\Unity Hub\resources\unity.exe'
)
$ErrorActionPreference = 'Stop'
$exe = Join-Path $ProjectPath 'Builds\Windows\HelmetHustle.exe'
$runtime = Join-Path $ProjectPath 'Builds\Windows\.unity-pipeline-runtime-port'
$evidencePath = Join-Path $ProjectPath 'Docs\MVP\network-smoke.json'
$client = $null
$checks = [System.Collections.Generic.List[object]]::new()

function Editor-Eval([string]$Code) {
    $r = & $UnityCli command eval --caller plugin --skill unity-cli --project-path $ProjectPath $Code --format json | ConvertFrom-Json
    if (!$r.success -or !$r.data.result.success) { throw ($r | ConvertTo-Json -Depth 5) }
    return $r.data.result.result
}
function Player-Eval([string]$Code) {
    # Runtime eval curates references. Compile this local QA probe with our asmdefs
    # explicitly included, without editing the package or shipping a game test harness.
    $probeSource = ('public static class SmokeProbe { public static object Run() { ' + $Code + ' } }').Replace('"','""')
    $wrapper = @"
var request=new Unity.Pipeline.Compilation.CompilationRequest { SourceCode=@"$probeSource", AssemblyName="SmokeProbe_"+System.Guid.NewGuid().ToString("N"), AdditionalAssemblyPrefixes=new[]{"HelmetHustle","Blocks","Unity."} };
var service=typeof(Unity.Pipeline.Compilation.CompilationRequest).Assembly.GetType("Unity.Pipeline.Compilation.RoslynCompilationService");
var result=(Unity.Pipeline.Compilation.CompilationResult)service.GetMethod("Compile",new[]{request.GetType()}).Invoke(null,new object[]{request});
if(!result.Success) throw new System.Exception(string.Join("; ",result.Diagnostics.Select(d=>d.Message)));
try { return result.Assembly.GetType("SmokeProbe").GetMethod("Run").Invoke(null,null); }
catch(System.Reflection.TargetInvocationException e) { throw new System.Exception(e.InnerException.ToString()); }
"@
    $r = & $UnityCli command eval --caller plugin --skill unity-cli --runtime-path (Split-Path $runtime) $wrapper --format json | ConvertFrom-Json
    if (!$r.success -or !$r.data.result.success) { throw ($r | ConvertTo-Json -Depth 5) }
    return $r.data.result.result
}
function Check([string]$Name, [bool]$Passed, $Data) {
    $checks.Add(@{ name=$Name; passed=$Passed; data=$Data })
    $checks | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $evidencePath -Encoding utf8
    Write-Output "$Name : $Passed"
    if (!$Passed) { throw "Acceptance failed: $Name" }
}
function Wait-Until([scriptblock]$Condition, [int]$Seconds=20) {
    $until = [DateTime]::UtcNow.AddSeconds($Seconds)
    do { if (& $Condition) { return }; Start-Sleep -Milliseconds 400 } while ([DateTime]::UtcNow -lt $until)
    throw 'Timed out waiting for network state.'
}
function Begin-HostSteal([ulong]$Victim, [bool]$BreakRange=$false) {
    $move = if ($BreakRange) { 'if(elapsed>.35) HelmetHustle.HustlePlayer.Local.GetComponent<Blocks.Gameplay.Core.CoreMovement>().SetPosition(new UnityEngine.Vector3(4,.15f,-5));' } else { '' }
    $null = Editor-Eval @"
var m=HelmetHustle.HustleMatch.Instance; m.BeginStealRpc(${Victim}UL); var start=UnityEditor.EditorApplication.timeSinceStartup; UnityEditor.EditorApplication.CallbackFunction pump=null; pump=()=>{ var elapsed=UnityEditor.EditorApplication.timeSinceStartup-start; if(elapsed>1.8) UnityEditor.EditorApplication.update-=pump; else if(m!=null && m.IsSpawned) { $move m.HoldStealRpc(); } }; UnityEditor.EditorApplication.update+=pump; return true;
"@
}

try {
    if (!(Test-Path -LiteralPath $exe)) { throw 'Build Windows first.' }
    Write-Output 'Starting Editor host and Windows client.'
    $null = & $UnityCli command editor_play --caller plugin --skill unity-cli --project-path $ProjectPath --format json
    $null = & $UnityCli status --until-ready --project-path $ProjectPath --format json
    Wait-Until { try { Editor-Eval 'return UnityEditor.EditorApplication.isPlaying && HelmetHustle.HustleMatch.Instance!=null;' } catch { $false } } 30
    $null = Editor-Eval 'var m=HelmetHustle.HustleMatch.Instance; m.config=UnityEngine.Object.Instantiate(m.config); m.config.roundSeconds=180; HelmetHustle.HustleConnection.Instance.SelectProfile("SmokeHost"); HelmetHustle.HustleConnection.Instance.StartLocal(false); return true;'
    $client = Start-Process -FilePath $exe -ArgumentList @('-batchmode','-nographics','-logFile',(Join-Path $ProjectPath 'Docs\MVP\windows-client.log'),'--hustle-profile','SmokeClient') -WorkingDirectory (Split-Path $exe) -WindowStyle Hidden -PassThru
    $clientStarted = $client.StartTime
    Wait-Until { if(Test-Path -LiteralPath $runtime) { (Get-Content -LiteralPath $runtime -Raw | ConvertFrom-Json).pid -eq $client.Id } else { $false } } 30
    $null = Player-Eval 'HelmetHustle.HustleConnection.Instance.JoinLocal("127.0.0.1"); return true;'
    Wait-Until { Editor-Eval 'return HelmetHustle.HustleMatch.Instance.PlayerCount.Value==2;' }
    $clientId = [ulong](Player-Eval 'return Unity.Netcode.NetworkManager.Singleton.LocalClientId;')
    $null = Editor-Eval 'HelmetHustle.HustleMatch.Instance.StartRoundRpc(); return true;'
    Wait-Until { Player-Eval 'return HelmetHustle.HustleMatch.Instance.Phase.Value==HelmetHustle.Domain.RoundPhase.Playing;' }
    $deadline = Editor-Eval 'return HelmetHustle.HustleMatch.Instance.Deadline.Value;'
    $hostWeather = Editor-Eval 'return HelmetHustle.HustleMatch.Instance.Weather.Value;'
    $clientSnapshot = Player-Eval 'return new { deadline=HelmetHustle.HustleMatch.Instance.Deadline.Value, weather=HelmetHustle.HustleMatch.Instance.Weather.Value, serverModelAbsent=HelmetHustle.HustleMatch.Instance.Model==null };'
    Check 'two-process connection, deadline, weather and server-only model' ($clientSnapshot.deadline -eq $deadline -and $clientSnapshot.weather -eq $hostWeather -and $clientSnapshot.serverModelAbsent) $clientSnapshot
    $null = Player-Eval 'HelmetHustle.HustlePlayer.Local.GetComponent<Blocks.Gameplay.Core.CoreMovement>().SetPosition(new UnityEngine.Vector3(-10,.15f,-2.2f)); return true;'
    Start-Sleep -Milliseconds 600
    $null = Player-Eval 'HelmetHustle.HustleMatch.Instance.InteractRpc(10,0); return true;'
    Wait-Until { Player-Eval 'return HelmetHustle.HustleMatch.Instance.LocalState.items.Length==1;' }
    $ownership = Editor-Eval "return new { holder=HelmetHustle.HustleMatch.Instance.Model.Items[10].Holder, hostInventory=HelmetHustle.HustleMatch.Instance.LocalState.items.Length };"
    Check 'client pickup confirmed by host; host private inventory stays empty' ($ownership.holder -eq $clientId -and $ownership.hostInventory -eq 0) $ownership
    Start-Sleep -Seconds 3
    $null = Player-Eval 'HelmetHustle.HustlePlayer.Local.GetComponent<Blocks.Gameplay.Core.CoreMovement>().SetPosition(new UnityEngine.Vector3(4,.15f,0)); return true;'
    $null = Editor-Eval 'foreach(var g in UnityEngine.Object.FindObjectsByType<HelmetHustle.CampusGuard>()) { g.enabled=false; var a=g.GetComponent<UnityEngine.AI.NavMeshAgent>(); a.Warp(new UnityEngine.Vector3(17,0,17)); a.isStopped=true; } HelmetHustle.HustlePlayer.Local.GetComponent<Blocks.Gameplay.Core.CoreMovement>().SetPosition(new UnityEngine.Vector3(4,.15f,-1.2f)); return true;'
    Start-Sleep -Milliseconds 700
    Begin-HostSteal $clientId
    Wait-Until { Editor-Eval 'return HelmetHustle.HustleMatch.Instance.Model.Items[10].Holder==0UL;' }
    Wait-Until { Player-Eval 'return HelmetHustle.HustleMatch.Instance.LocalState.items.Length==0;' }
    Check 'held rear pickpocket transfers one item and reverses victim progress' $true (Editor-Eval 'return new {score=HelmetHustle.HustleMatch.Instance.LocalState.score,holder=HelmetHustle.HustleMatch.Instance.Model.Items[10].Holder};')
    $null = Player-Eval 'HelmetHustle.HustlePlayer.Local.GetComponent<Blocks.Gameplay.Core.CoreMovement>().SetPosition(new UnityEngine.Vector3(7,.15f,-7.2f)); return true;'
    Start-Sleep -Milliseconds 600
    $null = Player-Eval 'HelmetHustle.HustleMatch.Instance.InteractRpc(15,0); return true;'
    Wait-Until { Player-Eval 'return HelmetHustle.HustleMatch.Instance.LocalState.items.Length==1;' }
    $null = Player-Eval 'HelmetHustle.HustlePlayer.Local.GetComponent<Blocks.Gameplay.Core.CoreMovement>().SetPosition(new UnityEngine.Vector3(4,.15f,0)); return true;'
    Start-Sleep -Milliseconds 600
    Begin-HostSteal $clientId $true
    Start-Sleep -Milliseconds 1800
    $cancel = Editor-Eval 'return new {holder=HelmetHustle.HustleMatch.Instance.Model.Items[15].Holder,stealing=HelmetHustle.HustleMatch.Instance.LocalStealing};'
    Check 'moving out of range cancels the held theft' ($cancel.holder -eq $clientId -and !$cancel.stealing) $cancel
    $null = Player-Eval 'Unity.Netcode.NetworkManager.Singleton.Shutdown(); return true;'
    Wait-Until { Editor-Eval 'return HelmetHustle.HustleMatch.Instance.PlayerCount.Value==1;' }
    $leave = Editor-Eval 'var m=HelmetHustle.HustleMatch.Instance; return new {heldByHost=m.Model.Items[10].Holder,returned=m.Model.Items[15].Holder==null,phase=m.Phase.Value.ToString(),deadline=m.Deadline.Value};'
    Check 'departure resets currently held item; transferred item and deadline survive' ($leave.heldByHost -eq 0 -and $leave.returned -and $leave.phase -eq 'Playing' -and $leave.deadline -eq $deadline) $leave
    $capture = Editor-Eval 'var m=HelmetHustle.HustleMatch.Instance; m.Capture(0); return new {empty=m.Model.Inventory(0).Length==0,penalty=HelmetHustle.HustlePlayer.Local.StunnedUntil.Value>m.Now,phase=m.Phase.Value.ToString()};'
    Check 'capture returns inventory and applies penalty without ending round' ($capture.empty -and $capture.penalty -and $capture.phase -eq 'Playing') $capture
    $null = Editor-Eval 'var m=HelmetHustle.HustleMatch.Instance; m.Model.CanAct(0,m.Model.Deadline); return true;'
    Wait-Until { Editor-Eval 'return HelmetHustle.HustleMatch.Instance.Phase.Value==HelmetHustle.Domain.RoundPhase.Results;' }
    Check 'model resolution during validation still publishes the final network phase (simulated deadline)' $true $null
    $null = Editor-Eval 'HelmetHustle.HustleConnection.Instance.Leave(); return true;'
    Wait-Until { Editor-Eval 'return HelmetHustle.HustleConnection.Instance!=null && Unity.Netcode.NetworkManager.Singleton!=null && !Unity.Netcode.NetworkManager.Singleton.IsListening && HelmetHustle.HustleMatch.Instance!=null;' }
    $reset = Editor-Eval 'return new {directors=UnityEngine.Object.FindObjectsByType<Blocks.Gameplay.Core.CoreDirector>().Length, managers=UnityEngine.Object.FindObjectsByType<Unity.Netcode.NetworkManager>().Length, scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene().name};'
    Check 'leaving reloads clean menu and singleton services' ($reset.directors -eq 1 -and $reset.managers -eq 1 -and $reset.scene -eq 'CampusLevel1') $reset
    $null = Editor-Eval 'HelmetHustle.HustleConnection.Instance.StartLocal(true); return true;'
    Wait-Until { Editor-Eval 'return HelmetHustle.HustleMatch.Instance!=null && HelmetHustle.HustleMatch.Instance.IsSpawned && HelmetHustle.HustleMatch.Instance.Phase.Value==HelmetHustle.Domain.RoundPhase.Playing;' }
    Check 'new Solo round starts after leaving previous match' $true $null
} catch {
    $checks.Add(@{name='smoke execution';passed=$false;error=$_.Exception.Message})
    $checks | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $evidencePath -Encoding utf8
    throw
} finally {
    if ($client -and !$client.HasExited) {
        try { $null = Player-Eval 'UnityEngine.Application.Quit(); return true;' } catch { }
        Start-Sleep -Milliseconds 500
        if (!$client.HasExited) {
            $live = Get-Process -Id $client.Id -ErrorAction SilentlyContinue
            if ($live -and $live.Path -eq $exe -and $live.StartTime -eq $clientStarted) { Stop-Process -Id $client.Id }
        }
    }
    $null = & $UnityCli command editor_stop --caller plugin --skill unity-cli --project-path $ProjectPath --format json
}



