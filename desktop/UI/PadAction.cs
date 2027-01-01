namespace Relay
{
    // A private cue can run while a different copy of the same pad is paused.
    // Only the program copies determine what another press on the pad will do.
    internal struct PadBoardState
    {
        bool running,paused;
        internal bool Preview;
        internal bool Playing=>running||paused;
        internal bool Paused=>paused&&!running;
        internal bool Mixed=>paused&&running;
        internal void Add(bool preview,bool isPaused)
        {
            if(preview)Preview=true;
            else if(isPaused)paused=true;
            else running=true;
        }
    }

    public partial class Controller
    {
        // Called on the dispatcher. Scan the live entries once, with no LINQ or
        // per-frame allocations. A token can be paused from the mixer as well
        // as from a pad, so prefer the host flags once its first poll arrives.
        internal PadBoardState BoardState(int padId)
        {
            var state=new PadBoardState();
            foreach(var item in entries.Values)
                if(item.Pad.Id==padId)
                    state.Add(item.Preview,item.Transport?.Paused??(item.PauseAt!=0));
            return state;
        }
    }

    internal static class PadAction
    {
        // Match Controller.PlayCore. A paused loop still stops on press, and
        // one-shot retriggers are ignored until the last copy has finished.
        internal static string Key(string mode,PadBoardState state)
        {
            if(mode=="Hold"||mode=="Hold loop")return "hold";
            if(!state.Playing)return "play";
            switch(mode)
            {
                case "Play / stop":case "Loop":return "stop";
                case "Pause / resume":return state.Mixed?"toggle":state.Paused?"resume":"pause";
                case "Restart":return "restart";
                case "Overlap":return "layer";
                case "One shot":return "wait";
                default:return "play";
            }
        }

        internal static string Label(string key,string language)
        {
            bool de=language=="de",fr=language=="fr",es=language=="es";
            switch(key)
            {
                case "stop":return de?"Stopp":fr?"Arrêter":es?"Parar":"Stop";
                case "pause":return de?"Pause":fr?"Pause":es?"Pausar":"Pause";
                case "resume":return de?"Weiter":fr?"Reprendre":es?"Seguir":"Resume";
                case "restart":return de?"Neustart":fr?"Rejouer":es?"Reiniciar":"Restart";
                case "layer":return de?"Dazu":fr?"Ajouter":es?"Añadir":"Layer";
                case "hold":return de?"Halten":fr?"Maintenir":es?"Mantén":"Hold";
                case "wait":return de?"Warten":fr?"Attendre":es?"Espera":"Wait";
                case "toggle":return de?"Umschalten":fr?"Inverser":es?"Alternar":"Toggle";
                default:return de?"Abspielen":fr?"Lire":es?"Reproducir":"Play";
            }
        }

        internal static string Hint(string key,string language)
        {
            bool de=language=="de",fr=language=="fr",es=language=="es";
            switch(key)
            {
                case "stop":return de?"Drücken zum Stoppen":fr?"Appuyer pour arrêter":es?"Pulsa para detener":"Press to stop";
                case "pause":return de?"Drücken zum Pausieren":fr?"Appuyer pour mettre en pause":es?"Pulsa para pausar":"Press to pause";
                case "resume":return de?"Drücken zum Fortsetzen":fr?"Appuyer pour reprendre":es?"Pulsa para reanudar":"Press to resume";
                case "restart":return de?"Drücken für Wiedergabe von vorn":fr?"Appuyer pour recommencer":es?"Pulsa para reiniciar":"Press to restart";
                case "layer":return de?"Drücken für eine weitere Kopie":fr?"Appuyer pour superposer une copie":es?"Pulsa para superponer otra copia":"Press to layer another copy";
                case "hold":return de?"Zum Abspielen gedrückt halten":fr?"Maintenir pour lire":es?"Mantén pulsado para reproducir":"Hold to play";
                case "wait":return de?"Erneutes Abspielen erst nach Ende der Wiedergabe":fr?"Attendre la fin avant de relancer":es?"Espera a que termine antes de repetir":"Wait for playback to finish before replaying";
                case "toggle":return de?"Drücken wechselt bei jeder Kopie zwischen Pause und Wiedergabe":fr?"Appuyer pour inverser la pause de chaque copie":es?"Pulsa para alternar la pausa de cada copia":"Press to pause playing copies and resume paused copies";
                default:return "";
            }
        }

        internal static string Status(PadBoardState state,string language)
        {
            bool de=language=="de",fr=language=="fr",es=language=="es";
            if(state.Mixed)return de?"Teilweise pausiert":fr?"Certaines lectures en pause":es?"Algunas copias en pausa":"Some copies paused";
            if(state.Paused)return de?"Pausiert":fr?"En pause":es?"En pausa":"Paused";
            if(state.Playing)return de?"Wiedergabe":fr?"En lecture":es?"En reproducción":"Playing";
            return "";
        }
    }
}
