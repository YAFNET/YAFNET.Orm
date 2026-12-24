// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

#if NET481

namespace System.Runtime.CompilerServices;

/// <summary>
/// The compiler needs this type for init properties, .NET Framework does not have it.
/// </summary>
#pragma warning disable S2094 // the compiler only looks for the name
internal static class IsExternalInit;
#pragma warning restore S2094

#endif
