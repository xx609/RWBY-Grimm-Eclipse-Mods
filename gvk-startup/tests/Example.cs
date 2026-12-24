using System;

// An ordinary GVK plugin with no dependency on the startup component.
public static class ExamplePlugin
{
    public static void Start() { AppDomain.CurrentDomain.SetData("ExampleEnabled", true); }
    public static void Stop() { AppDomain.CurrentDomain.SetData("ExampleEnabled", false); }
}
