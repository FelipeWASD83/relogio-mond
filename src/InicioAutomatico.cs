using System;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace RelogioMond;

// "Iniciar com o Windows": uma linha em HKCU\...\Run abrindo o iniciar.pyw pelo pythonw.
public static class InicioAutomatico
{
    const string Chave = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Nome = "RelogioMond";
    const string TaskName = "Desktop Glow - Relogio Mond";
    // where the Task Manager writes that the person turned an entry off
    const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    // the first call only repeats the saved choice when the app opens; a different value later is the person choosing
    static bool? _last;

    static string? Comando()
    {
        var pythonw = Environment.GetEnvironmentVariable("RELOGIO_PYTHONW");
        if (string.IsNullOrEmpty(pythonw) || !File.Exists(pythonw))
        {
            foreach (var d in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
            {
                var c = Path.Combine(d.Trim(), "pythonw.exe");
                if (d.Length > 0 && File.Exists(c) && !c.Contains("WindowsApps", StringComparison.OrdinalIgnoreCase)) { pythonw = c; break; }
            }
        }
        var script = Path.Combine(Caminhos.Raiz, "iniciar.pyw");
        if (string.IsNullOrEmpty(pythonw) || !File.Exists(script)) return null;
        return $"\"{pythonw}\" \"{script}\"";
    }

    public static void Aplicar(bool ligado)
    {
        if (App.Marca != "") return;
        bool chosen = _last != null && _last != ligado;
        _last = ligado;
        try
        {
            ApplyToTask(Path.Combine(Caminhos.Raiz, "iniciar.pyw"), ligado, chosen);
            if (chosen)
            {
                using var approved = Registry.CurrentUser.OpenSubKey(ApprovedKey, true);
                approved?.DeleteValue(Nome, false);
            }
            using var k = Registry.CurrentUser.CreateSubKey(Chave);
            if (!ligado)
            {
                if (k.GetValue(Nome) != null) k.DeleteValue(Nome, false);
                return;
            }
            var cmd = Comando();
            if (cmd == null)
            {
                Log.Escrever("iniciar com o Windows: não achei o pythonw nem o iniciar.pyw");
                return;
            }
            if ((k.GetValue(Nome) as string) != cmd) k.SetValue(Nome, cmd);
        }
        catch (Exception e)
        {
            Log.Escrever("iniciar com o Windows: " + e.Message);
        }
    }

    /// <summary>
    /// The Desktop Glow setup also opens the app at logon with a scheduled task, ahead of the Run queue, so the switch has
    /// to rule it too. Turned off, not deleted: choosing "on" again brings the early start back. Only the task that opens
    /// this copy is touched, and only the person's own choice turns it on.
    /// </summary>
    static void ApplyToTask(string target, bool on, bool chosen)
    {
        if (on && !chosen) return;
        var type = Type.GetTypeFromProgID("Schedule.Service");
        if (type == null) return;
        dynamic service = Activator.CreateInstance(type)!;
        try
        {
            dynamic task;
            try
            {
                service.Connect();
                task = service.GetFolder("\\").GetTask(TaskName);
            }
            catch (Exception e) when (e is IOException or COMException or UnauthorizedAccessException) { return; }
            string xml = WebUtility.HtmlDecode((string)task.Xml);
            if (xml.Contains(target, StringComparison.OrdinalIgnoreCase) && (bool)task.Enabled != on) task.Enabled = on;
        }
        finally { Marshal.FinalReleaseComObject(service); }
    }
}
