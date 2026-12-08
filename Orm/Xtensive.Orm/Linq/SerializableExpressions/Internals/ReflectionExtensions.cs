// Copyright (C) 2010 Xtensive LLC.
// All rights reserved.
// For conditions of distribution and use, see license.
// Created by: Alexis Kochetov
// Created:    2010.02.25

using System;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using Xtensive.Core;

namespace Xtensive.Linq.SerializableExpressions.Internals
{
  internal static class ReflectionExtensions
  {
    public static string ToSerializableForm(this Type type) 
      => type?.AssemblyQualifiedName;

    public static Type GetTypeFromSerializableForm(this string serializedValue) 
      => serializedValue == null ? null : Type.GetType(serializedValue);

    public static string ToSerializableForm(this MethodInfo method)
    {
      if (method == null)
        return null;

      var serializableName = method.DeclaringType.AssemblyQualifiedName + Environment.NewLine;
      if (!method.IsGenericMethod)
        serializableName += method.ToString();
      else
        serializableName += method.GetGenericMethodDefinition() + Environment.NewLine +
                            string.Join(Environment.NewLine,
                                        method.GetGenericArguments().Select(static ty => ty.ToSerializableForm()).ToArray());
      return serializableName;
    }

    public static MethodInfo GetMethodFromSerializableForm(this string serializedValue)
    {
      if (serializedValue == null) 
        return null;

      var fullName = SplitString(serializedValue);
      var name = fullName[1];
      var type = Type.GetType(fullName[0]);
      var publicMethods = type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);
      var method = publicMethods.FirstOrDefault(m => m.ToString() == name);
      if (method == null) {
        var nonPublicMethods = type.GetMethods(BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
        method = nonPublicMethods.First(m => m.ToString() == name);
      }

      if (method.IsGenericMethod)
        method = method.MakeGenericMethod(fullName.Skip(2).Select(s => GetTypeFromSerializableForm(s)).ToArray());
      return method;
    }

    public static string ToSerializableForm(this MemberInfo member)
    {
      if (member == null)
        return null;

      return member.DeclaringType.AssemblyQualifiedName + Environment.NewLine + member;
    }

    public static MemberInfo GetMemberFromSerializableForm(this string serializedValue)
    {
      if (serializedValue == null)
        return null;

      var fullName = SplitString(serializedValue);
      var name = fullName[1];
      var type = Type.GetType(fullName[0]);
      var publicMemberss = type.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);
      var member = publicMemberss.FirstOrDefault(m => m.ToString() == name);
      if (member == null) {
        var nonPublicMembers = type.GetMembers(BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
        member = nonPublicMembers.First(m => m.ToString() == name);
      }

      return member;
    }

    public static string ToSerializableForm(this ConstructorInfo obj)
    {
      if (obj == null)
        return null;
      return obj.DeclaringType.AssemblyQualifiedName + Environment.NewLine + obj;
    }

    public static ConstructorInfo GetConstructorFromSerializableForm(this string serializedValue)
    {
      if (serializedValue == null)
        return null;
      var fullName = SplitString(serializedValue);
      var name = fullName[1];
      var newObj = Type.GetType(fullName[0]).GetConstructors().First(m => m.ToString() == name);
      return newObj;
    }

    public static void AddArray<T>(this SerializationInfo info, string key, T[] array)
    {
      ArgumentValidator.EnsureArgumentNotNullOrEmpty(key, nameof(key));
      ArgumentNullException.ThrowIfNull(array);

      info.AddValue($"{key}Count", array.Length);
      for (int i = 0; i < array.Length; i++)
        info.AddValue($"{key}_{i}", array[i]);
    }

    public static T[] GetArrayFromSerializableForm<T>(this SerializationInfo info, string key)
    {
      ArgumentValidator.EnsureArgumentNotNullOrEmpty(key, nameof(key));

      var count = info.GetInt32($"{key}Count");
      var array = new T[count];
      for (int i = 0; i < count; i++)
        array[i] = (T) info.GetValue($"{key}_{i}", typeof (T));

      return array;
    }

    private static string[] SplitString(string str)
    {
      return str.Split(str.Contains(Environment.NewLine) 
        ? new[] {Environment.NewLine} 
        : new[] {"\n"}, StringSplitOptions.None);
    }
  }
}
