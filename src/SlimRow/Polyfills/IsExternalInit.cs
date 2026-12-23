// Copyright (c) Ingo Herbote
// Licensed under the Apache License, Version 2.0
// SPDX-License-Identifier: Apache-2.0

#if NET481

namespace System.Runtime.CompilerServices;

/// <summary>
/// The compiler needs this type for init properties, .NET Framework does not have it.
/// </summary>
internal static class IsExternalInit;

#endif
