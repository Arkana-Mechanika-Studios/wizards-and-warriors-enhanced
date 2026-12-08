using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using SDL;

namespace WW.Host.Sdl;

// new: SDL3's folder dialog made synchronous for the launcher's Browse buttons, after Darklands Restoration's SdlDialogs.Pick (the user's own code, GPL-3): rewrite/PROVENANCE.md
/// <summary>
/// SDL3's own "choose a folder" dialog. SDL answers by callback, possibly on another thread; this waits for it while the window's events are pumped,
/// so the launcher's window stays alive and the call returns the folder (null: cancelled).
/// </summary>
internal static unsafe class FolderDialog
{
    // new: what the dialog's callback hands back
    private sealed class Answer
    {
        public volatile bool Done;
        public string? Folder;
        public string? Error;
    }

    /// <summary>Shows the dialog over <paramref name="window"/>, opening at <paramref name="start"/>; returns the folder chosen, or null when cancelled.</summary>
    /// <exception cref="NotSupportedException">The system has no folder dialog; the message says why.</exception>
    public static string? Pick(SDL_Window* window, string title, string start)
    {
        var answer = new Answer();
        var handle = GCHandle.Alloc(answer);
        try
        {
            // the title is shown through the dialog's properties
            var properties = SDL3.SDL_CreateProperties();
            SDL3.SDL_SetStringProperty(properties, SDL3.SDL_PROP_FILE_DIALOG_TITLE_STRING, title);
            SDL3.SDL_SetPointerProperty(properties, SDL3.SDL_PROP_FILE_DIALOG_WINDOW_POINTER, (nint)window);
            if (Directory.Exists(start))
            {
                SDL3.SDL_SetStringProperty(properties, SDL3.SDL_PROP_FILE_DIALOG_LOCATION_STRING, start);
            }
            SDL3.SDL_ShowFileDialogWithProperties(SDL_FileDialogType.SDL_FILEDIALOG_OPENFOLDER, &Done, GCHandle.ToIntPtr(handle), properties);
            SDL3.SDL_DestroyProperties(properties);
            while (!answer.Done)
            {
                SDL3.SDL_PumpEvents();
                Thread.Sleep(15);
            }
        }
        finally
        {
            handle.Free();
        }
        return answer.Error is { } error ? throw new NotSupportedException("The folder dialog could not be shown (" + error + ").") : answer.Folder;
    }

    // SDL's answer: the folders chosen (a null-terminated list; null for an error; empty for a cancel)
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void Done(nint userdata, byte** files, int filter)
    {
        var answer = (Answer)GCHandle.FromIntPtr(userdata).Target!;
        if (files == null)
        {
            answer.Error = SDL3.SDL_GetError();
        }
        else if (files[0] != null)
        {
            answer.Folder = NativeText.Utf8(files[0]);
        }
        answer.Done = true;
    }
}
