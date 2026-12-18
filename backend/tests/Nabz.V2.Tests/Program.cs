/*
 File: backend/tests/Nabz.V2.Tests/Program.cs
 Description: Offline fallback runner when VSTest local testhost transport is unavailable
 Parent Dependencies: xUnit assertions
*/
using System.Reflection;
using Xunit;

var facts = Assembly.GetExecutingAssembly().GetTypes()
    .SelectMany(t => t.GetMethods(BindingFlags.Instance | BindingFlags.Public)
        .Where(m => m.GetCustomAttribute<FactAttribute>() is not null).Select(m => (Type: t, Method: m)))
    .ToArray();
var failed = 0;
foreach (var (type, method) in facts)
{
    try
    {
        if (method.Invoke(Activator.CreateInstance(type), null) is Task task) await task;
        Console.WriteLine($"PASS {type.Name}.{method.Name}");
    }
    catch (Exception ex)
    {
        failed++;
        Console.Error.WriteLine($"FAIL {type.Name}.{method.Name}: {(ex.InnerException ?? ex).Message}");
    }
}
Console.WriteLine($"{facts.Length - failed}/{facts.Length} offline facts passed.");
return failed == 0 && facts.Length > 0 ? 0 : 1;
