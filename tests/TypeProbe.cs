using System;
using System.Reflection;

internal static class TypeProbe
{
    private static void Main()
    {
        string[] names = new string[] { "MpeInstaller.PackageClass", "MpeCore.PackageClass" };
        foreach (string n in names)
        {
            Type t = null;
            try { t = Type.GetType(n + ", MpeCore"); } catch { }
            if (t == null)
            {
                foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                {
                    Type c = a.GetType(n);
                    if (c != null) { t = c; break; }
                }
            }
            Console.WriteLine(n + " -> " + (t == null ? "NOT FOUND" : "OK"));
            if (t == null) continue;
            foreach (PropertyInfo p in t.GetProperties())
            {
                Console.WriteLine("  P " + p.PropertyType.Name + " " + p.Name);
            }
            foreach (FieldInfo f in t.GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                Console.WriteLine("  F " + f.FieldType.Name + " " + f.Name);
            }
            foreach (PropertyInfo p in t.GetProperties())
            {
                if (p.Name == "GeneralInfo" || p.Name == "Info")
                {
                    Type g = p.PropertyType;
                    Console.WriteLine("  --- " + p.Name + " (" + g.FullName + ") ---");
                    foreach (PropertyInfo gp in g.GetProperties())
                        Console.WriteLine("    P " + gp.PropertyType.Name + " " + gp.Name);
                    foreach (FieldInfo gf in g.GetFields(BindingFlags.Public | BindingFlags.Instance))
                        Console.WriteLine("    F " + gf.FieldType.Name + " " + gf.Name);
                }
            }
        }
    }
}
