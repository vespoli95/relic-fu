using System.Collections;
using System.IO;
using RelicRumble.Config;
using RelicRumble.Classes;
using RelicRumble.Core;
using RelicRumble.Net;
using RelicRumble.UI;
using UnityEngine;
public class LocalGraphicsProbe : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Check()
    {
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-graphicsTest") >= 0)
            new GameObject("probe").AddComponent<LocalGraphicsProbe>();
    }
    void Update() { if(!Application.isEditor && Time.realtimeSinceStartup>100) Application.Quit(4); }
    IEnumerator Start()
    {
        Application.runInBackground = true;
        var mm = MatchManager.Instance;
        if (mm.State==MatchState.Title)
        {
            yield return new WaitForSecondsRealtime(.5f);
            yield return Shot("title-screen-opening");
            yield return new WaitForSecondsRealtime(ConfigManager.Current.title.introSeconds+2f);
            yield return Shot("title-screen");
            mm.OpenLobby();
        }
        yield return new WaitForSecondsRealtime(2.5f);
        yield return Shot("lobby");
        var cfg = ConfigManager.Current;
        for(int i=0;i<8;i++) { mm.ToggleSlotMode(i); mm.SetSlotClass(i,ClassCatalog.GetByIndex(i).Id); }
        cfg.match.teamMode=true;
        yield return new WaitForSecondsRealtime(.3f);
        yield return Shot("party");
        var ui = FindAnyObjectByType<PartyHudUI>();
        ui.PickingArena=true;
        yield return Shot("picker");
        ui.PickingArena=false;
        // Show the art without starting the server or triggering a firewall prompt.
        PhoneRoom.Instance.Visible=true;
        yield return Shot("phones");
        PhoneRoom.Instance.Visible=false;
        var drawer = FindAnyObjectByType<SettingsMenu>();
        foreach(SettingsMenu.Page page in System.Enum.GetValues(typeof(SettingsMenu.Page)))
        {
            drawer.SetOpen(true,page);
            yield return Shot("settings-"+page.ToString().ToLower());
        }
        drawer.SetOpen(false);
        cfg.match.teamMode=false;
        foreach(var slot in mm.Slots) mm.Remove(slot);
        mm.SetSlotClass(0,ClassId.Pyromancer);
        mm.SetSlotClass(1,ClassId.Pyromancer);
        mm.StartFromLobby();
        yield return new WaitForSecondsRealtime(2f);
        yield return Shot("entrance");
        while(mm.EntranceRemaining>0) yield return null;
        yield return new WaitForSecondsRealtime(.4f);
        yield return Shot("countdown");
        while(mm.State==MatchState.Countdown) yield return null;
        yield return new WaitForSecondsRealtime(.4f);
        yield return Shot("title");
        yield return new WaitForSecondsRealtime(1.5f);
        yield return Shot("quick");
        mm.Fighters[0].GetComponent<ClassAbilityRunner>().TryActivate();
        yield return new WaitForSecondsRealtime(.25f);
        yield return Shot("nova");
        mm.Pause(true);
        yield return Shot("pause");
        mm.ReturnToLobby();
        yield return null;
        cfg.match.roundStartCountdown=.15f;
        for(int i=0;i<8;i++) mm.Slots[i]=new PlayerSlotSetup{SlotIndex=i,Name=i==0?"Player 1":"Bot "+i,IsBot=i!=0,IsJoined=true,SelectedClass=ClassCatalog.GetByIndex(i).Id,TeamIndex=i%2};
        cfg.arena.arenaPreset=1;
        mm.StartNewMatch();
        yield return new WaitForSecondsRealtime(2f);
        yield return Shot("entrance-8");
        mm.ReturnToLobby();
        yield return null;
        cfg.match.battleTitleSeconds=cfg.match.entranceSeconds=0;
        for(int id=1;id<=RelicRumble.Arena.ArenaThemeBlueprints.Count;id++)
        {
            cfg.arena.arenaPreset=id;
            mm.StartNewMatch();
            yield return new WaitForSecondsRealtime(.45f);
            yield return Shot("arena-"+id);
            if (!Physics.Raycast(Vector3.up*5,Vector3.down,10,1<<1)) Debug.LogError("Floor missed "+id);
            foreach(var f in mm.Fighters) f.GetComponent<ClassAbilityRunner>().TryActivate();
            if(id==1) {
                yield return new WaitForSecondsRealtime(.22f);
                yield return Shot("abilities");
            }
            yield return new WaitForSecondsRealtime(.68f);
            if(id==1 || id==3 || id==6) yield return Shot("battle-"+id);
            mm.ReturnToLobby();
            yield return null;
        }
        cfg.arena.arenaPreset=2;
        cfg.arena.arenaWidth=35;
        cfg.arena.arenaDepth=22;
        cfg.arena.pillarCount=10;
        mm.StartNewMatch();
        yield return new WaitForSecondsRealtime(.55f);
        yield return Shot("custom");
        foreach(var f in mm.Fighters)
            CombatClip.Play(((int)f.ClassDef.Id).ToString(),f.transform,f.transform.position,Vector3.right,Vector3.one);
        yield return new WaitForSecondsRealtime(.35f);
        yield return Shot("effects");
        mm.ReturnToLobby();
        yield return null;
        cfg.arena.arenaWidth=41;
        cfg.arena.arenaDepth=26;
        cfg.arena.pillarCount=7;
        cfg.arena.arenaPreset=10;
        cfg.match.pointsToWin=1;
        cfg.match.roundTimeSeconds=5;
        cfg.match.suddenDeathShrinkSpeed=6;
        cfg.match.gamePaceScale=1.5f;
        cfg.match.teamMode=true;
        mm.StartNewMatch();
        yield return new WaitForSecondsRealtime(5f);
        yield return Shot("teams");
        bool sudden=false;
        for(int i=0;i<200 && mm.State!=MatchState.MatchOver;i++)
        {
            if (!sudden && mm.IsSuddenDeath) { sudden=true; yield return Shot("sudden"); }
            yield return new WaitForSecondsRealtime(.1f);
        }
        yield return Shot("results");
        Application.Quit();
    }
    IEnumerator Shot(string name)
    {
        yield return new WaitForEndOfFrame();
        Debug.Log("CAPTURE "+name+" "+MatchManager.Instance.State+" "+MatchManager.Instance.Fighters.Count);
        var tex=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
        tex.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);
        string root=Path.Combine(Application.dataPath,Application.isEditor ? ".." : "../../..");
        string folder=Path.GetFullPath(Path.Combine(root,"screenshots/unity"));
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder,name+".png"),tex.EncodeToPNG());
        Destroy(tex);
    }
}
