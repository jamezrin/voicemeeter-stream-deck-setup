param(
    [Parameter(Mandatory)][string]$OutputDirectory,
    [Parameter(Mandatory)][string]$DeckModel,
    [Parameter(Mandatory)][string]$Compiler
)

$ErrorActionPreference='Stop'
$root = $PSScriptRoot
$plugin = Join-Path $OutputDirectory 'io.github.jamezrin.voicemeeterdesk.sdPlugin'
$icons = Join-Path $plugin 'icons'
New-Item -ItemType Directory -Path $icons -Force | Out-Null
$artDll = Join-Path $OutputDirectory 'DeskControlArt.dll'
$csc = $Compiler
& $csc /nologo /target:library /codepage:65001 /warnaserror+ /r:System.Drawing.dll "/out:$artDll" "$root\DeskArt.cs"
if ($LASTEXITCODE -ne 0) { throw 'Key art did not build' }
[void][System.Reflection.Assembly]::LoadFrom($artDll)
function Image([string]$id,[string]$shape,[string]$label,[string]$status,[string]$accent,[bool]$lit=$false) {
    $file=Join-Path $icons ($id + '.png')
    [DeskArt]::Render($file,$shape,$label,$status,$accent,$lit)
}
function Write-Json($path,$value) {
    $json=$value | ConvertTo-Json -Depth 20 -Compress
    [IO.File]::WriteAllText($path,$json,[Text.UTF8Encoding]::new($false))
}
$cyan='#75E8DF'
$violet='#CBB6FF'
$blue='#95BCFF'
$gold='#FFC881'
$rose='#FFA99D'
$white='#CEE2F0'
$dim='#9EAABC'

Image 'brand' 'mixer' 'DESK' 'CONTROL' $cyan $true
$audio = @(
    @{id='mic'; shape='mic'; label='MIC'; idle='MUTED'; active='LIVE'; color=$rose; desc='Mute or unmute the configured microphone in both B1 and B2.'},
    @{id='game-mic'; shape='mic'; label='GAME MIC'; idle='MUTED IN GAME'; active='LIVE IN GAME'; color=$rose; desc='Mute the game microphone and pause ducking while keeping game music and Discord audio available.'},
    @{id='game-music'; shape='transmit'; label='GAME MUSIC'; idle='OFF'; active='LIVE ON B2'; color=$rose; desc='Toggle the AUX music send to game chat on B2.'},
    @{id='ducking'; shape='duck'; label='DUCKING'; idle='BYPASSED'; active='READY'; color=$cyan; desc='Toggle ducking and show the live game music and ducking status.'},
    @{id='headset'; shape='headset'; label='HEADSET'; idle='USB / WIRED'; active='SELECTED'; color=$cyan; desc='Set Voicemeeter A1 to the configured headset.'},
    @{id='speakers'; shape='speakers'; label='SPEAKERS'; idle='OUTPUT'; active='SELECTED'; color=$cyan; desc='Set Voicemeeter A1 to the configured speakers.'},
    @{id='music-down'; shape='note-minus'; label='GAME LEVEL'; idle='−2 dB'; color=$cyan; desc='Lower the B2 music level by 2 dB.'},
    @{id='music-up'; shape='note-plus'; label='GAME LEVEL'; idle='+2 dB'; color=$cyan; desc='Raise the B2 music level by 2 dB.'},
    @{id='monitor-music-down'; shape='note-minus'; label='MY MUSIC'; idle='−2 dB'; color=$violet; desc='Lower the music in your A1 listening mix by 2 dB.'},
    @{id='monitor-music-up'; shape='note-plus'; label='MY MUSIC'; idle='+2 dB'; color=$violet; desc='Raise the music in your A1 listening mix by 2 dB.'},
    @{id='airpods'; shape='airpods'; label='AIRPODS'; idle='STEREO'; active='SELECTED'; color=$cyan; desc='Switch A1 to the connected stereo AirPods playback endpoint.'},
    @{id='monitor-aorus'; shape='desktop'; label='AORUS'; idle='FO27Q2'; active='SELECTED'; color=$cyan; desc='Switch A1 to the AORUS FO27Q2 HDMI audio output.'},
    @{id='monitor-u27'; shape='desktop'; label='U27G4R'; idle='MONITOR'; active='SELECTED'; color=$cyan; desc='Switch A1 to the U27G4R monitor output.'},
    @{id='fifine-output'; shape='headset'; label='FIFINE JACK'; idle='USB OUTPUT'; active='SELECTED'; color=$cyan; desc='Switch A1 to the headphone jack on the configured microphone.'},
    @{id='optical'; shape='optical'; label='OPTICAL'; idle='OUTPUT'; active='SELECTED'; color=$cyan; desc='Switch A1 to Realtek digital output.'},
    @{id='output-prev'; shape='left'; label='PREVIOUS'; idle='OUTPUT'; color=$white; desc='Preview the previous available physical output.'},
    @{id='output-select'; shape='sound'; label='CHOOSE OUTPUT'; idle='TAP TO SWITCH'; color=$cyan; desc='Switch A1 to the output shown on this key.'},
    @{id='output-next'; shape='right'; label='NEXT'; idle='OUTPUT'; color=$white; desc='Preview the next available physical output.'},
    @{id='voicemod-route'; shape='mic'; label='VOICEMOD'; idle='CLEAN MIC'; active='FX IN CHAT'; color=$violet; desc='Switch Discord and game chat between the configured microphone and Voicemod.'},
    @{id='voicemod-clean'; shape='mic'; label='CLEAN MIC'; idle='CHAT ROUTE'; color=$cyan; desc='Route the clean configured microphone to Discord and game chat.'; multi=$true},
    @{id='restart'; shape='restart'; label='RESET AUDIO'; idle='HOLD TO RUN'; color=$rose; desc='Hold for at least 0.75 seconds to restart the Voicemeeter audio engine.'}
)
$pluginActions = @()
foreach ($item in $audio) {
    $idleColor=if($item.id -eq 'game-music'){$cyan}elseif($item.id -eq 'ducking'){$gold}else{$item.color}
    $idleShape=if($item.id -in 'mic','game-mic'){'mic-off'}else{$item.shape}
    Image $item.id $idleShape $item.label $item.idle $idleColor
    if($item.active){
        $activeColor=if($item.id -in 'mic','game-mic'){$cyan}else{$item.color}
        Image ($item.id+'-on') $item.shape $item.label $item.active $activeColor $true
        Image ($item.id+'-offline') $item.shape $item.label 'UNAVAILABLE' $dim
    }
    $definition=@{
        UUID=('io.github.jamezrin.voicemeeterdesk.'+$item.id)
        Name=$item.label
        Tooltip=$item.desc
        Icon=('icons/'+$item.id)
        Controllers=@('Keypad')
        States=@(@{Image=('icons/'+$item.id); ShowTitle=$false})
        UserTitleEnabled=$false
    }
    if($item.multi){$definition.SupportedInMultiActions=$true}
    $pluginActions+=$definition
}
Image 'ducking-music-off' 'duck' 'DUCKING' 'GAME MUSIC OFF' $dim
Image 'ducking-wait' 'duck' 'DUCKING' 'WAITING FOR MUSIC' $gold
Image 'ducking-active' 'duck' 'DUCKING' 'LOWERING MUSIC' $rose $true
Image 'ducking-game-mic-off' 'duck' 'DUCKING' 'GAME MIC MUTED' $dim
Image 'game-mic-all-muted' 'mic-off' 'GAME MIC' 'ALL MICS MUTED' $rose
Image 'clean-chat' 'mic' 'CLEAN MIC' 'STOP ALL SOUNDS' $cyan $true
Write-Json "$plugin\manifest.json" @{
    '$schema'='https://schemas.elgato.com/streamdeck/plugins/manifest.json'
    UUID='io.github.jamezrin.voicemeeterdesk'
    Name='Desk Control'
    Author='jamezrin'
    Description='Local Voicemeeter Potato audio control.'
    Category='Desk Control'
    CategoryIcon='icons/brand'
    Icon='icons/brand'
    Version='1.4.0.0'
    SDKVersion=2
    CodePath='DeskAudio.exe'
    CodePathWin='DeskAudio.exe'
    OS=@(@{Platform='windows'; MinimumVersion='10'})
    Software=@{MinimumVersion='7.1'}
    Actions=$pluginActions
}

$artwork=@(
    @('play','play','PLAY / PAUSE',$violet), @('previous','previous','PREVIOUS',$violet),
    @('next','next','NEXT TRACK',$violet), @('outputs-page','right','OUTPUTS',$white),
    @('home-page','left','HOME',$white), @('vol-down','vol-minus','PC VOL −',$violet),
    @('vol-up','vol-plus','PC VOL +',$violet), @('vol-mute','vol-mute','PC MUTE',$violet),
    @('voicemod-page','right','VOICEMOD',$violet), @('outputs-back','left','OUTPUTS',$white)
)
foreach($a in $artwork) { Image $a[0] $a[1] $a[2] '' $a[3] }
Image 'discord-mic-live' 'mic' 'DISCORD MIC' 'LIVE' $violet $true
Image 'discord-mic-muted' 'mic-off' 'DISCORD MIC' 'MUTED' $rose
Image 'discord-listening' 'headset' 'DISCORD AUDIO' 'LISTENING' $violet $true
Image 'discord-deafened' 'deafen' 'DISCORD AUDIO' 'DEAFENED' $rose
function Id { [guid]::NewGuid().ToString() }
$archive=Join-Path $OutputDirectory 'Desk Control.streamDeckProfile'
$staging=Join-Path ([IO.Path]::GetTempPath()) ('DeskControlProfile-'+(Id))
New-Item -ItemType Directory -Path $staging | Out-Null
$profile=Join-Path $staging ((Id).ToUpperInvariant()+'.sdProfile')
$pageHome=Id
$pageDesk=Id
$pageVoice=Id
$pathHome=Join-Path $profile ('Profiles\'+$pageHome.ToUpperInvariant())
$pathDesk=Join-Path $profile ('Profiles\'+$pageDesk.ToUpperInvariant())
$pathVoice=Join-Path $profile ('Profiles\'+$pageVoice.ToUpperInvariant())
foreach($p in $pathHome,$pathDesk,$pathVoice) { New-Item -ItemType Directory -Path "$p\Images" -Force | Out-Null }
Write-Json "$profile\manifest.json" @{
    Device=@{Model=$DeckModel;UUID=''}
    Name='Desk Control'
    Pages=@{Current=$pageHome;Default=$pageHome;Pages=@($pageHome,$pageDesk,$pageVoice)}
    Version='3.0'
}

function Action([string]$id,[string]$uuid,[string]$name,$settings,[string]$page) {
    $state=@{ShowTitle=$false}
    if($uuid -notlike 'io.github.jamezrin.voicemeeterdesk.*') {
        Copy-Item -LiteralPath "$icons\$id.png" -Destination "$page\Images\$id.png"
        $state.Image="Images/$id.png"
    }
    @{
        ActionID=(Id); LinkedTitle=$true; Name=$name; Resources=$null
        Settings=$settings; State=0; States=@($state); UUID=$uuid
    }
}
function Local-Audio($id,$name,$page) {
    Action $id "io.github.jamezrin.voicemeeterdesk.$id" $name @{} $page
}
function Media($id,$idx,$page) {
    Action $id 'com.elgato.streamdeck.system.multimedia' 'Multimedia' @{actionIdx=$idx} $page
}
function Page-Nav($id,$direction,$page) {
    $action=Action $id "com.elgato.streamdeck.page.$direction" 'Page' @{} $page
    $action.Plugin=@{Name='Pages';UUID='com.elgato.streamdeck.page';Version='1.0'}
    $action
}

$voicemodId='net.voicemod.windowsdesktop'
$voicemodVersion='6.0.8'
$voicemodActions=@{
    voicechangerswitch=@{Name='Voice Changer On/Off';Count=2}
    addvoice=@{Name='Change Voice';Count=1}
    randomvoice=@{Name='Random Voice';Count=1}
    hearmyvoiceswitch=@{Name='Hear Myself On/Off';Count=2}
    pushtomemesound=@{Name='Play Sound';Count=1}
    badlanguage=@{Name='Instant Censor Beep';Count=2}
    stopallsounds=@{Name='Stop All Sounds';Count=1}
}
function Voicemod-Action($id,$settings=@{}) {
    $definition=$voicemodActions[$id]
    @{
        ActionID=(Id); LinkedTitle=$true; Name=$definition.Name; Resources=$null
        Settings=$settings; State=0; States=@(1..($definition.Count) | ForEach-Object { @{} })
        UUID="$voicemodId.$id"; Plugin=@{Name='Voicemod'; UUID=$voicemodId; Version=$voicemodVersion}
    }
}

function Clean-Chat($page) {
    $action=Action 'clean-chat' 'com.elgato.streamdeck.multiactions.routine' 'Multi Action' @{} $page
    $action.Plugin=@{Name='Multi Action';UUID='com.elgato.streamdeck.multiactions';Version='1.0'}
    $action.Actions=@(
        @{Actions=@((Local-Audio 'voicemod-clean' 'Clean FIFINE mic' $page), (Voicemod-Action 'stopallsounds'))},
        @{Actions=@()}
    )
    $action
}

$homeKeys=@{
    '0,0'=(Local-Audio 'mic' 'Microphone' $pathHome)
    '1,0'=(Local-Audio 'game-mic' 'Game Mic' $pathHome)
    '4,0'=(Local-Audio 'headset' 'Headset' $pathHome)
    '0,1'=(Local-Audio 'game-music' 'Game Music' $pathHome)
    '1,1'=(Local-Audio 'ducking' 'Ducking' $pathHome)
    '2,1'=(Local-Audio 'music-down' 'Lower game music' $pathHome)
    '3,1'=(Local-Audio 'music-up' 'Raise game music' $pathHome)
    '4,1'=(Local-Audio 'speakers' 'Speakers' $pathHome)
    '0,2'=(Page-Nav 'outputs-page' 'next' $pathHome)
    '1,2'=(Media 'previous' 0 $pathHome)
    '2,2'=(Media 'play' 1 $pathHome)
    '3,2'=(Media 'next' 2 $pathHome)
    '4,2'=(Local-Audio 'airpods' 'AirPods' $pathHome)
}
$nativeDiscord = '{"3,0":{"Settings":{"isInMultiAction":false},"LinkedTitle":true,"State":0,"Name":"Deafen","Plugin":{"Name":"Discord","UUID":"com.elgato.discord","Version":"2.4.1.130"},"UUID":"com.elgato.discord.deafen","States":[{},{}],"Resources":null},"2,0":{"Settings":{"isInMultiAction":false},"LinkedTitle":true,"State":0,"Name":"Mute","Plugin":{"Name":"Discord","UUID":"com.elgato.discord","Version":"2.4.1.130"},"UUID":"com.elgato.discord.mute","States":[{},{}],"Resources":null}}' | ConvertFrom-Json -AsHashtable
$discordArt=@{
    'com.elgato.discord.mute'=@('discord-mic-live','discord-mic-muted')
    'com.elgato.discord.deafen'=@('discord-listening','discord-deafened')
}
foreach ($slot in $nativeDiscord.Keys) {
    $action=$nativeDiscord[$slot]
    $action.ActionID=Id
    $action.States=@(foreach($image in $discordArt[$action.UUID]) {
        Copy-Item -LiteralPath "$icons\$image.png" -Destination "$pathHome\Images\$image.png"
        @{Image="Images/$image.png";ShowTitle=$false}
    })
    $homeKeys[$slot]=$action
}
$outputKeys=@{
    '2,0'=(Local-Audio 'monitor-music-up' 'Raise personal music' $pathDesk)
    '0,0'=(Local-Audio 'restart' 'Hold to restart audio' $pathDesk)
    '1,0'=(Local-Audio 'monitor-music-down' 'Lower personal music' $pathDesk)
    '3,0'=(Local-Audio 'monitor-aorus' 'AORUS monitor' $pathDesk)
    '4,0'=(Local-Audio 'monitor-u27' 'U27G4R monitor' $pathDesk)
    '0,1'=(Local-Audio 'fifine-output' 'FIFINE headphone jack' $pathDesk)
    '1,1'=(Local-Audio 'optical' 'Realtek optical' $pathDesk)
    '2,1'=(Local-Audio 'output-prev' 'Previous output' $pathDesk)
    '3,1'=(Local-Audio 'output-select' 'Switch to chosen output' $pathDesk)
    '4,1'=(Local-Audio 'output-next' 'Next output' $pathDesk)
    '0,2'=(Page-Nav 'home-page' 'previous' $pathDesk)
    '1,2'=(Media 'vol-down' 6 $pathDesk)
    '2,2'=(Media 'vol-up' 5 $pathDesk)
    '3,2'=(Media 'vol-mute' 4 $pathDesk)
    '4,2'=(Page-Nav 'voicemod-page' 'next' $pathDesk)
}
$voiceKeys=@{
    '0,0'=(Local-Audio 'voicemod-route' 'Voicemod chat routing' $pathVoice)
    '1,0'=(Voicemod-Action 'voicechangerswitch')
    '2,0'=(Voicemod-Action 'addvoice')
    '3,0'=(Voicemod-Action 'randomvoice')
    '4,0'=(Voicemod-Action 'hearmyvoiceswitch')
    '0,1'=(Voicemod-Action 'pushtomemesound')
    '1,1'=(Voicemod-Action 'pushtomemesound')
    '2,1'=(Voicemod-Action 'badlanguage')
    '3,1'=(Voicemod-Action 'stopallsounds')
    '4,1'=(Local-Audio 'mic' 'Microphone' $pathVoice)
    '0,2'=(Page-Nav 'outputs-back' 'previous' $pathVoice)
    '2,2'=(Clean-Chat $pathVoice)
}
Write-Json "$pathHome\manifest.json" @{Controllers=@(@{Type='Keypad';Actions=$homeKeys});Name='Home';Icon=''}
Write-Json "$pathDesk\manifest.json" @{Controllers=@(@{Type='Keypad';Actions=$outputKeys});Name='Outputs';Icon=''}
Write-Json "$pathVoice\manifest.json" @{Controllers=@(@{Type='Keypad';Actions=$voiceKeys});Name='Voicemod';Icon=''}
if(Test-Path -LiteralPath $archive){Remove-Item -LiteralPath $archive}
[IO.Compression.ZipFile]::CreateFromDirectory($staging,$archive,[IO.Compression.CompressionLevel]::Optimal,$false)
$resolved=(Resolve-Path -LiteralPath $staging).Path
if($resolved.StartsWith([IO.Path]::GetTempPath(),[StringComparison]::OrdinalIgnoreCase) -and (Split-Path -Leaf $resolved) -like 'DeskControlProfile-*'){
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
