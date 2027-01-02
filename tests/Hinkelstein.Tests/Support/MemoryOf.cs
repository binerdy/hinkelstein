using System.Reflection;

namespace Hinkelstein.Tests.Support;

// Everything an attacker could reach from one object: its texts, and its bytes written as base64.
internal static class MemoryOf
{
    public static IEnumerable<string> TextsIn(object root)
    {
        var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
        var waiting = new Stack<object>([root]);
        while (waiting.TryPop(out var found))
        {
            if (found is string text)
            {
                yield return text;
            }
            else if (found is byte[] bytes)
            {
                yield return Convert.ToBase64String(bytes);
            }
            else if (found.GetType().IsValueType || seen.Add(found))
            {
                foreach (var part in PartsOf(found))
                {
                    waiting.Push(part);
                }
            }
        }
    }

    private static IEnumerable<object> PartsOf(object whole)
    {
        var type = whole.GetType();
        if (type.IsPrimitive || type.IsEnum || type.IsPointer || whole is Type or Delegate or Assembly or MemberInfo or Thread)
        {
            return [];
        }

        return whole is Array array ? array.Cast<object?>().OfType<object>() : FieldsOf(type).Where(field => !field.FieldType.IsPointer && !field.FieldType.IsByRefLike).Select(field => field.GetValue(whole)).OfType<object>();
    }

    private static IEnumerable<FieldInfo> FieldsOf(Type? type)
    {
        for (; type is not null; type = type.BaseType)
        {
            foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                yield return field;
            }
        }
    }
}
