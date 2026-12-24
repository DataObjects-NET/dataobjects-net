// Copyright (C) 2003-2010 Xtensive LLC.
// All rights reserved.
// For conditions of distribution and use, see license.
// Created by: Denis Krjuchkov
// Created:    2009.07.03

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Xtensive.Reflection;

namespace Xtensive.Sql
{
  /// <summary>
  /// A collection of <see cref="TypeMapping"/> objects.
  /// </summary>
  public sealed class TypeMappingRegistry
  {
    public IReadOnlyDictionary<Type, TypeMapping> Mappings { get; private set; }
    public IReadOnlyDictionary<SqlType, Type> ReverseMappings { get; private set; }

    public TypeMapping this[Type type] { get { return GetMapping(type); } }
    
    public TypeMapping TryGetMapping(Type type)
    {
      if (type.IsEnum)
        type = Enum.GetUnderlyingType(type);

      TypeMapping result;
      Mappings.TryGetValue(type, out result);
      return result;
    }

    public TypeMapping GetMapping(Type type)
    {
      var result = TryGetMapping(type);
      if (result==null)
        throw new NotSupportedException(string.Format(
          Strings.ExTypeXIsNotSupported, type.GetFullName()));
      return result;
    }

    /// <summary>
    /// Converts the specified <see cref="SqlType"/> to corresponding .NET type.
    /// </summary>
    /// <param name="sqlType">The type to convert.</param>
    /// <returns>Converter type.</returns>
    public Type MapSqlType(SqlType sqlType)
    {
      Type type;
      if (!ReverseMappings.TryGetValue(sqlType, out type))
        throw new NotSupportedException(string.Format(
          Strings.ExTypeXIsNotSupported, sqlType.Name));
      return type;
    }

    // Constructors

    public TypeMappingRegistry(IEnumerable<TypeMapping> mappings, IEnumerable<KeyValuePair<SqlType, Type>> reverseMappings)
    {
      Mappings = new ReadOnlyDictionary<Type, TypeMapping>(mappings.ToDictionary(static m => m.Type));
      ReverseMappings = new ReadOnlyDictionary<SqlType, Type>(reverseMappings.ToDictionary(static r => r.Key, static r => r.Value));
    }
  }
}