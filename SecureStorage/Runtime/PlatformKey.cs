using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine;
#endif

namespace GGFramework.Core.SecureStorage
{
    // Wrap the installation secret only. Never use a device identifier or a bundled key.
    internal static class PlatformKey
    {
        internal static byte[] RandomBytes(int count)
        {
            var bytes=new byte[count];
            using(var rng=RandomNumberGenerator.Create())rng.GetBytes(bytes);
            return bytes;
        }

#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN && !UNITY_EDITOR
        [StructLayout(LayoutKind.Sequential)]
        struct Blob { public int size; public IntPtr data; }
        [DllImport("crypt32.dll",SetLastError=true)]
        static extern bool CryptProtectData(ref Blob data,IntPtr description,IntPtr entropy,IntPtr reserved,IntPtr prompt,int flags,out Blob output);
        [DllImport("crypt32.dll",SetLastError=true)]
        static extern bool CryptUnprotectData(ref Blob data,IntPtr description,IntPtr entropy,IntPtr reserved,IntPtr prompt,int flags,out Blob output);
        [DllImport("kernel32.dll")]
        static extern IntPtr LocalFree(IntPtr memory);

        static byte[] Transform(byte[] bytes,bool seal,string Alias)
        {
            var handle=GCHandle.Alloc(bytes,GCHandleType.Pinned);
            Blob output=default;
            try
            {
                var input=new Blob{data=handle.AddrOfPinnedObject(),size=bytes.Length};
                // CRYPTPROTECT_UI_FORBIDDEN, current Windows user scope.
                bool ok=seal?CryptProtectData(ref input,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,1,out output)
                    :CryptUnprotectData(ref input,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,1,out output);
                if(!ok||output.size<=0)throw new IOException("Windows could not unlock local storage.");
                var result=new byte[output.size];
                Marshal.Copy(output.data,result,0,result.Length);
                return result;
            }
            finally
            {
                handle.Free();
                if(output.data!=IntPtr.Zero)
                {
                    if(!seal)for(int i=0;i<output.size;i++)Marshal.WriteByte(output.data,i,0);
                    LocalFree(output.data);
                }
            }
        }
#elif UNITY_ANDROID && !UNITY_EDITOR
        // AndroidKeyStore keys never leave the provider. One alias per app sandbox.
        static byte[] Transform(byte[] bytes,bool seal,string Alias)
        {
            using var stores=new AndroidJavaClass("java.security.KeyStore");
            using var store=stores.CallStatic<AndroidJavaObject>("getInstance","AndroidKeyStore");
            store.Call("load",new object[]{null});
            if(!store.Call<bool>("containsAlias",Alias))
            {
                if(!seal)throw new IOException("Android storage key missing.");
                using var generators=new AndroidJavaClass("javax.crypto.KeyGenerator");
                using var generator=generators.CallStatic<AndroidJavaObject>("getInstance","AES","AndroidKeyStore");
                using var builder=new AndroidJavaObject("android.security.keystore.KeyGenParameterSpec$Builder",Alias,3);
                using var mode=builder.Call<AndroidJavaObject>("setBlockModes",(object)new[]{"GCM"});
                using var padding=builder.Call<AndroidJavaObject>("setEncryptionPaddings",(object)new[]{"NoPadding"});
                using var spec=builder.Call<AndroidJavaObject>("build");
                generator.Call("init",spec);
                using var generated=generator.Call<AndroidJavaObject>("generateKey");
            }
            using var key=store.Call<AndroidJavaObject>("getKey",Alias,null);
            using var ciphers=new AndroidJavaClass("javax.crypto.Cipher");
            using var cipher=ciphers.CallStatic<AndroidJavaObject>("getInstance","AES/GCM/NoPadding");
            var input=new sbyte[bytes.Length];
            Buffer.BlockCopy(bytes,0,input,0,bytes.Length);
            if(seal)
            {
                cipher.Call("init",1,key);
                var iv=cipher.Call<sbyte[]>("getIV");
                if(iv.Length!=12)throw new IOException("Invalid storage nonce.");
                var data=cipher.Call<sbyte[]>("doFinal",(object)input);
                var result=new byte[12+data.Length];
                Buffer.BlockCopy(iv,0,result,0,12);
                Buffer.BlockCopy(data,0,result,12,data.Length);
                return result;
            }
            if(bytes.Length<28)throw new IOException("Invalid storage key.");
            var nonce=new sbyte[12];
            Buffer.BlockCopy(bytes,0,nonce,0,12);
            using var parameters=new AndroidJavaObject("javax.crypto.spec.GCMParameterSpec",128,nonce);
            cipher.Call("init",2,key,parameters);
            var plain=cipher.Call<sbyte[]>("doFinal",input,12,input.Length-12);
            var secret=new byte[plain.Length];
            Buffer.BlockCopy(plain,0,secret,0,plain.Length);
            return secret;
        }
#elif UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")]
        static extern int GGStorageKey(string service,string account,[In,Out] byte[] key,int create);
#else
        static byte[] Transform(byte[] bytes,bool seal,string Alias) => throw new PlatformNotSupportedException("Secure game storage unavailable on this platform.");
#endif
        internal static byte[] Open(string alias,ref string wrapped)
        {
            bool create=wrapped==null;
            byte[] secret;
#if UNITY_IOS && !UNITY_EDITOR
            if(create)wrapped=Guid.NewGuid().ToString("N");
            if(!Guid.TryParseExact(wrapped,"N",out _))throw new IOException("Invalid key reference.");
            secret=create?RandomBytes(64):new byte[64];
            if(GGStorageKey(alias,wrapped,secret,create?1:0)!=0)throw new IOException("Keychain unavailable.");
#else
            if(create)
            {
                secret=RandomBytes(64);
                wrapped=Convert.ToBase64String(Transform(secret,true,alias));
            }
            else secret=Transform(Convert.FromBase64String(wrapped),false,alias);
#endif
            if(secret.Length!=64)throw new IOException("Invalid storage key.");
            return secret;
        }
    }
}
