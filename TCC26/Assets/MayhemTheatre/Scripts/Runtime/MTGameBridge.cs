using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace PopAdventure.MayhemTheatre
{
    /// <summary>
    /// Ponte opcional com o SEU GameManager (vinis = moeda, fragmentos do Disco Dourado). Funciona por reflexão: procura a classe
    /// pelo nome (MTSettings.gameManagerType), pega o singleton (Instance) e chama o primeiro método que existir da lista
    /// (MTSettings.addVinylMethods ...). Se não achar nada, só avisa uma vez no Console — use os UnityEvents do MTLevelController
    /// (onVinylCollected / onFragmentCollected) para ligar à mão.
    /// </summary>
    public static class MTGameBridge
    {
        static readonly Dictionary<string, MethodInfo> methodCache = new Dictionary<string, MethodInfo>();
        static Type managerType;
        static bool typeSearched;
        static readonly HashSet<string> warned = new HashSet<string>();

        public static bool AddVinyls(int amount)
        {
            MTSettings s = MTSettings.Get();
            return Call(s, s.addVinylMethods, amount, "vinil");
        }

        public static bool AddFragment()
        {
            MTSettings s = MTSettings.Get();
            return Call(s, s.addFragmentMethods, 1, "fragmento");
        }

        static bool Call(MTSettings s, string[] names, int amount, string what)
        {
            if (!s.autoBridge || string.IsNullOrEmpty(s.gameManagerType) || names == null) return false;

            Type t = FindManagerType(s.gameManagerType);
            if (t == null) { Warn("tipo:" + s.gameManagerType, "[MT] Ponte: classe '" + s.gameManagerType + "' não encontrada. Ajuste MTSettings > Game Manager Type ou ligue MTLevelController.onVinylCollected / onFragmentCollected."); return false; }

            object instance = FindInstance(t, s.instanceMembers);
            if (instance == null) { Warn("inst:" + t.Name, "[MT] Ponte: não achei a instância de " + t.Name + " (singleton 'Instance' ou objeto na cena)."); return false; }

            for (int i = 0; i < names.Length; i++)
            {
                if (string.IsNullOrEmpty(names[i])) continue;
                MethodInfo m = FindMethod(t, names[i]);
                if (m == null) continue;
                ParameterInfo[] ps = m.GetParameters();
                try
                {
                    if (ps.Length == 0) m.Invoke(instance, null);
                    else if (ps.Length == 1 && ps[0].ParameterType == typeof(int)) m.Invoke(instance, new object[] { amount });
                    else if (ps.Length == 1 && ps[0].ParameterType == typeof(float)) m.Invoke(instance, new object[] { (float)amount });
                    else continue;
                    return true;
                }
                catch (Exception e)
                {
                    Warn("exc:" + names[i], "[MT] Ponte: erro ao chamar " + t.Name + "." + names[i] + ": " + e.Message);
                }
            }
            Warn("met:" + what, "[MT] Ponte: " + t.Name + " não tem nenhum método de " + what + " conhecido (" + string.Join(", ", names) + "). Ligue o UnityEvent do MTLevelController à mão ou acrescente o nome em MTSettings.");
            return false;
        }

        static Type FindManagerType(string name)
        {
            if (typeSearched && managerType != null && managerType.Name == name) return managerType;
            typeSearched = true;
            managerType = null;
            Assembly[] asms = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < asms.Length; i++)
            {
                Type[] types;
                try { types = asms[i].GetTypes(); }
                catch (ReflectionTypeLoadException e) { types = e.Types; }
                catch (Exception) { continue; }
                if (types == null) continue;
                for (int k = 0; k < types.Length; k++)
                {
                    Type x = types[k];
                    if (x != null && x.Name == name && typeof(Component).IsAssignableFrom(x)) { managerType = x; return x; }
                }
            }
            return null;
        }

        static object FindInstance(Type t, string[] members)
        {
            const BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.FlattenHierarchy;
            if (members != null)
            {
                for (int i = 0; i < members.Length; i++)
                {
                    PropertyInfo p = t.GetProperty(members[i], F);
                    if (p != null)
                    {
                        object v = p.GetValue(null, null);
                        if (v is UnityEngine.Object && (UnityEngine.Object)v == null) v = null;
                        if (v != null) return v;
                    }
                    FieldInfo f = t.GetField(members[i], F);
                    if (f != null)
                    {
                        object v = f.GetValue(null);
                        if (v is UnityEngine.Object && (UnityEngine.Object)v == null) v = null;
                        if (v != null) return v;
                    }
                }
            }
#if UNITY_2022_2_OR_NEWER
            UnityEngine.Object o = UnityEngine.Object.FindFirstObjectByType(t);
#else
            UnityEngine.Object o = UnityEngine.Object.FindObjectOfType(t);
#endif
            return o;
        }

        static MethodInfo FindMethod(Type t, string name)
        {
            string key = t.FullName + "." + name;
            MethodInfo m;
            if (methodCache.TryGetValue(key, out m)) return m;
            m = null;
            MethodInfo[] all = t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.FlattenHierarchy);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].Name != name) continue;
                ParameterInfo[] ps = all[i].GetParameters();
                if (ps.Length == 0 || (ps.Length == 1 && (ps[0].ParameterType == typeof(int) || ps[0].ParameterType == typeof(float)))) { m = all[i]; break; }
            }
            methodCache[key] = m;
            return m;
        }

        static void Warn(string key, string msg)
        {
            if (warned.Add(key)) Debug.LogWarning(msg);
        }
    }
}
