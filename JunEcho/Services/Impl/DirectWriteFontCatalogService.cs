using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using CommonModel.Theming;

namespace JunEcho.Services.Impl
{
    /// <summary>
    /// 基于 DirectWrite 的系统字体枚举。首次调用在后台线程枚举并缓存，
    /// 只返回可用于正文的字体族，显示名优先使用中文。
    /// </summary>
    public sealed class DirectWriteFontCatalogService : IFontCatalogService
    {
        private static readonly string[] ChineseLocales = { "zh-cn", "zh-Hans", "zh", "zh-Hant" };
        private static readonly string[] EnglishLocales = { "en-us", "en" };

        /// <summary>纯图标/符号字体关键字（按名称过滤）。</summary>
        private static readonly string[] ExcludedNameTokens =
        {
            "icon", "icons", "mdl2", "symbol", "emoji", "wingdings", "webdings",
            "marlett", "hololens", "hidden", "vertical"
        };

        private readonly object _lock = new();
        private Task<FontCatalogInfo>? _cache;

        public Task<FontCatalogInfo> GetFontsAsync(CancellationToken cancellationToken = default)
        {
            lock (_lock)
            {
                _cache ??= Task.Run(EnumerateSafely, CancellationToken.None);
                return _cache;
            }
        }

        private static FontCatalogInfo EnumerateSafely()
        {
            var stopwatch = Stopwatch.StartNew();
            try
            {
                var families = EnumerateDirectWrite();
                stopwatch.Stop();

                if (families.Count == 0)
                {
                    return CreateFallback(stopwatch.Elapsed);
                }

                return new FontCatalogInfo(SortFamilies(families), stopwatch.Elapsed, false);
            }
            catch (Exception ex) when (ex is COMException or DllNotFoundException or EntryPointNotFoundException or InvalidCastException)
            {
                stopwatch.Stop();
                return CreateFallback(stopwatch.Elapsed);
            }
        }

        private static FontCatalogInfo CreateFallback(TimeSpan elapsed)
        {
            var families = ThemeCatalog.CommonFontFamilies
                .Select(name => new FontFamilyInfo(name, name))
                .ToList();
            return new FontCatalogInfo(families, elapsed, true);
        }

        /// <summary>常用字体在前，其余按显示名排序（中文按当前区域排序规则）。</summary>
        private static IReadOnlyList<FontFamilyInfo> SortFamilies(List<FontFamilyInfo> families)
        {
            var common = ThemeCatalog.CommonFontFamilies;
            return families
                .OrderBy(f => CommonIndex(f.FamilyName, common))
                .ThenBy(f => f.DisplayName, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        private static int CommonIndex(string familyName, IReadOnlyList<string> common)
        {
            for (var i = 0; i < common.Count; i++)
            {
                if (string.Equals(common[i], familyName, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }

            return common.Count;
        }

        private static List<FontFamilyInfo> EnumerateDirectWrite()
        {
            var factory = CreateFactory();
            IDWriteFontCollection? collection = null;

            try
            {
                Marshal.ThrowExceptionForHR(factory.GetSystemFontCollection(out collection, false));
                if (collection is null)
                {
                    return new List<FontFamilyInfo>();
                }

                var count = collection.GetFontFamilyCount();
                var result = new List<FontFamilyInfo>((int)count);
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                for (uint i = 0; i < count; i++)
                {
                    IDWriteFontFamily? family = null;
                    IDWriteLocalizedStrings? names = null;

                    try
                    {
                        if (collection.GetFontFamily(i, out family) < 0 || family is null)
                        {
                            continue;
                        }

                        if (family.GetFamilyNames(out names) < 0 || names is null)
                        {
                            continue;
                        }

                        var display = GetLocalizedString(names, ChineseLocales) ??
                            GetLocalizedString(names, EnglishLocales);
                        var familyName = GetLocalizedString(names, EnglishLocales) ?? display;

                        if (string.IsNullOrWhiteSpace(familyName) || !IsUsableFontFamily(familyName, display))
                        {
                            continue;
                        }

                        if (!seen.Add(familyName))
                        {
                            continue;
                        }

                        result.Add(new FontFamilyInfo(
                            familyName,
                            string.IsNullOrWhiteSpace(display) ? familyName : display));
                    }
                    catch (COMException)
                    {
                        // 单个字体族读取失败不影响整体枚举。
                    }
                    finally
                    {
                        if (names is not null)
                        {
                            Marshal.ReleaseComObject(names);
                        }
                        if (family is not null)
                        {
                            Marshal.ReleaseComObject(family);
                        }
                    }
                }

                return result;
            }
            finally
            {
                if (collection is not null)
                {
                    Marshal.ReleaseComObject(collection);
                }
                Marshal.ReleaseComObject(factory);
            }
        }

        /// <summary>
        /// 过滤纯图标/符号字体、隐藏字体与垂直排版变体；同族多字重不重复（DirectWrite 本身按族返回）。
        /// </summary>
        private static bool IsUsableFontFamily(string familyName, string? displayName)
        {
            if (familyName.StartsWith('@') || familyName.StartsWith('.'))
            {
                return false;
            }

            foreach (var token in ExcludedNameTokens)
            {
                if (familyName.Contains(token, StringComparison.OrdinalIgnoreCase) ||
                    (displayName?.Contains(token, StringComparison.OrdinalIgnoreCase) ?? false))
                {
                    return false;
                }
            }

            return true;
        }

        private static string? GetLocalizedString(IDWriteLocalizedStrings strings, string[] locales)
        {
            foreach (var locale in locales)
            {
                if (strings.FindLocaleName(locale, out var index, out var exists) >= 0 && exists)
                {
                    var value = ReadString(strings, index);
                    if (!string.IsNullOrWhiteSpace(value))
                    {
                        return value;
                    }
                }
            }

            return strings.GetCount() > 0 ? ReadString(strings, 0) : null;
        }

        private static string? ReadString(IDWriteLocalizedStrings strings, uint index)
        {
            if (strings.GetStringLength(index, out var length) < 0 || length == 0)
            {
                return null;
            }

            var buffer = new StringBuilder((int)length + 1);
            return strings.GetString(index, buffer, (uint)buffer.Capacity) >= 0
                ? buffer.ToString()
                : null;
        }

        private static IDWriteFactory CreateFactory()
        {
            var iid = typeof(IDWriteFactory).GUID;
            var hr = DWriteCreateFactory(0, ref iid, out var factoryPointer);
            Marshal.ThrowExceptionForHR(hr);

            if (factoryPointer == IntPtr.Zero)
            {
                throw new InvalidCastException("DWriteCreateFactory 未返回工厂对象。");
            }

            try
            {
                return (IDWriteFactory)Marshal.GetObjectForIUnknown(factoryPointer);
            }
            finally
            {
                Marshal.Release(factoryPointer);
            }
        }

        [DllImport("dwrite.dll", ExactSpelling = true)]
        private static extern int DWriteCreateFactory(
            int factoryType,
            ref Guid iid,
            out IntPtr factory);

        // 只声明实际调用的槽位；未调用方法的签名不影响已调用槽位的偏移。
        [ComImport]
        [Guid("b859ee5a-d838-4b5b-a2e8-1adc7d93db48")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDWriteFactory
        {
            [PreserveSig]
            int GetSystemFontCollection(
                out IDWriteFontCollection fontCollection,
                [MarshalAs(UnmanagedType.Bool)] bool checkForUpdates);
        }

        [ComImport]
        [Guid("a84cee02-3eea-4eee-a827-87c1a02a0fcc")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDWriteFontCollection
        {
            [PreserveSig]
            uint GetFontFamilyCount();

            [PreserveSig]
            int GetFontFamily(uint index, out IDWriteFontFamily fontFamily);
        }

        [ComImport]
        [Guid("da20d8ef-812a-4c43-9802-62ec4abd7add")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDWriteFontFamily
        {
            // IDWriteFontList 槽位（未调用，保持顺序）
            [PreserveSig]
            int GetFontCollection(out IntPtr fontCollection);

            [PreserveSig]
            uint GetFontCount();

            [PreserveSig]
            int GetFont(uint index, out IntPtr font);

            [PreserveSig]
            int GetFamilyNames(out IDWriteLocalizedStrings names);
        }

        [ComImport]
        [Guid("08256209-099a-4b34-b86d-c22b110e7771")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDWriteLocalizedStrings
        {
            [PreserveSig]
            uint GetCount();

            [PreserveSig]
            int FindLocaleName(
                [MarshalAs(UnmanagedType.LPWStr)] string localeName,
                out uint index,
                [MarshalAs(UnmanagedType.Bool)] out bool exists);

            [PreserveSig]
            int GetLocaleNameLength(uint index, out uint length);

            void GetLocaleName(
                uint index,
                [Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder localeName,
                uint size);

            [PreserveSig]
            int GetStringLength(uint index, out uint length);

            [PreserveSig]
            int GetString(
                uint index,
                [Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder buffer,
                uint size);
        }
    }
}
