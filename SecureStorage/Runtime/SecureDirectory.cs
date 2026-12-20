using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Security.Cryptography;
using System.Collections.Generic;
using GGFramework.Core.Persistence;

namespace GGFramework.Core.SecureStorage
{
    /// <summary>One physical directory per installation and key domain. The host supplies
    /// a list of known relative legacy paths and any originals which must remain intact.
    /// Disk access and platform calls are deferred until first read or write.</summary>
    public sealed class SecureDirectory
    {
        const string Prefix="SG1.";
        readonly string root,alias;
        readonly Func<string,IEnumerable<string>> inventory;
        readonly Func<string,bool> keepSource;
        readonly object gate=new object();
        Vault active;

        public SecureDirectory(string root,string keyAlias,Func<string,IEnumerable<string>> legacyFiles=null,
            Func<string,bool> preserveSource=null)
        {
            if(string.IsNullOrWhiteSpace(root)||string.IsNullOrWhiteSpace(keyAlias))
                throw new ArgumentException("A private data directory and a key alias are required.");
            this.root=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar)+Path.DirectorySeparatorChar;
            alias=keyAlias;
            inventory=legacyFiles??(_=>Array.Empty<string>());
            keepSource=preserveSource??(_=>false);
        }

        static string Relative(string name)
        {
            if(string.IsNullOrWhiteSpace(name)||name.IndexOfAny(new[]{'|','\n','\r','\\',':','\0'})>=0 ||
               name.Split('/').Any(part=>part.Length==0||part=="."||part=="..")||
               name.StartsWith("storage-v1.",StringComparison.OrdinalIgnoreCase)||
               name.EndsWith(".backup",StringComparison.OrdinalIgnoreCase)||name.EndsWith(".tmp",StringComparison.OrdinalIgnoreCase)||
               name.EndsWith(".writer",StringComparison.OrdinalIgnoreCase)||name.EndsWith(".sealed",StringComparison.OrdinalIgnoreCase)||
               name.EndsWith(".sealing",StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Expected a relative record name with no reserved suffix.");
            return name;
        }

        public ITextStore FileAt(string relativeName) => new Record(this,Relative(relativeName));

        Vault Unlock()
        {
            lock(gate) return active??(active=new Vault(root,alias,inventory,keepSource));
        }

        sealed class Record : ITextStore
        {
            readonly string name;
            readonly SecureDirectory directory;
            readonly CompareExchangeTextFile disk;
            public Record(SecureDirectory directory,string name)
            {
                this.directory=directory;
                this.name=name;
                disk=new CompareExchangeTextFile(Path.Combine(directory.root,name)+(directory.keepSource(name)?".sealed":""));
            }
            public string Read()
            {
                try
                {
                    var vault=directory.Unlock();
                    var value=disk.Read();
                    return value==null?null:vault.Open(name,value);
                }
                catch(Exception e){throw new IOException("Local data could not be authenticated. Original files retained.",e);}
            }
            public void Write(string expected,string value)
            {
                if(value==null)throw new ArgumentNullException(nameof(value));
                try
                {
                    var vault=directory.Unlock();
                    string before=disk.Read();
                    if((before==null?null:vault.Open(name,before))!=expected)throw new IOException("Local save changed.");
                    disk.Write(before,vault.Seal(name,value));
                }
                catch(Exception e){throw new IOException("Local data could not be saved safely. Reload before retrying.",e);}
            }
        }

        sealed class Vault
        {
            readonly byte[] encryption=new byte[32],authentication=new byte[32];
            static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
            static readonly string[] Sidecars={"",".backup",".tmp"};
            static string Hash(string value)
            {
                using var sha=SHA256.Create();
                return Convert.ToBase64String(sha.ComputeHash(Utf8.GetBytes(value)));
            }
            public Vault(string root,string alias,Func<string,IEnumerable<string>> inventory,Func<string,bool> keepSource)
            {
                Directory.CreateDirectory(root);
                using var gate=new FileStream(Path.Combine(root,"storage-v1.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
                var header=new CompareExchangeTextFile(Path.Combine(root,"storage-v1.key"));
                string record=header.Read();
                int split=record?.IndexOf('\n')??-1;
                if(record!=null&&split<=0)throw new IOException("Invalid key record.");
                string wrapped=record?.Substring(0,split);
                byte[] secret=PlatformKey.Open(alias,ref wrapped);
                Buffer.BlockCopy(secret,0,encryption,0,32);
                Buffer.BlockCopy(secret,32,authentication,0,32);
                Array.Clear(secret,0,secret.Length);

                // Snapshot only native paths that existed at first unlock. Never scan exports or
                // accept a plain file created after enrollment. A crash resumes this exact list.
                if(record==null)
                {
                    var manifest=new StringBuilder();
                    foreach(string baseName in inventory(root).Select(Relative).Distinct(StringComparer.Ordinal))
                        foreach(string sidecar in Sidecars)
                        {
                            string name=baseName+sidecar,file=Path.Combine(root,name);
                            if(keepSource(name)&&File.Exists(file+".sealed"))throw new IOException("Installation key missing.");
                            if(!File.Exists(file))continue;
                            var raw=File.ReadAllText(file);
                            if(raw.StartsWith(Prefix,StringComparison.Ordinal))throw new IOException("Installation key missing.");
                            manifest.Append(name).Append('|').Append(Hash(raw)).Append('\n');
                        }
                    record=wrapped+"\n"+Seal("migration",manifest.ToString());
                    header.Write(null,record);
                    split=record.IndexOf('\n');
                }
                string plan=Open("migration",record.Substring(split+1));
                if(plan.Length==0)return;
                foreach(var line in plan.Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries))
                {
                    int join=line.IndexOf('|');
                    string name=line.Substring(0,join),file=Path.Combine(root,name);
                    string logical=name.EndsWith(".backup",StringComparison.Ordinal)?name.Substring(0,name.Length-7):
                        name.EndsWith(".tmp",StringComparison.Ordinal)?name.Substring(0,name.Length-4):name;
                    Relative(logical);
                    using var writer=new FileStream(Path.Combine(root,logical)+".writer",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
                    if(!File.Exists(file))continue;
                    string original=File.ReadAllText(file);
                    if(original.StartsWith(Prefix,StringComparison.Ordinal)){Open(logical,original);continue;}
                    if(Hash(original)!=line.Substring(join+1))throw new IOException("Legacy data changed during upgrade.");
                    string next=Seal(logical,original);
                    if(Open(logical,next)!=original)throw new IOException("Storage round trip failed.");
                    if(keepSource(name))
                    {
                        // Keep explicitly preserved sources byte-for-byte and use a sealed copy.
                        var guest=new CompareExchangeTextFile(file+".sealed");
                        string existing=guest.Read();
                        if(existing==null)guest.Write(null,next);
                        else if(Open(logical,existing)!=original)throw new IOException("Conflicting guest upgrade.");
                        continue;
                    }
                    // One-time conversion under the framework writer lock. A normal CAS here
                    // would copy a plaintext cookie over the user's previous backup.
                    string temp=file+".sealing";
                    File.WriteAllText(temp,next,Utf8);
                    File.Replace(temp,file,null);
                }
                header.Write(record,wrapped+"\n"+Seal("migration",""));
            }

            // Versioned encrypt-then-MAC. Independent random keys, new IV for every write.
            byte[] Tag(string name,byte[] data,int count)
            {
                using var mac=new HMACSHA256(authentication);
                byte[] purpose=Utf8.GetBytes(Prefix+name+"\0");
                mac.TransformBlock(purpose,0,purpose.Length,purpose,0);
                mac.TransformFinalBlock(data,0,count);
                return mac.Hash;
            }
            Aes Cipher()
            {
                var aes=Aes.Create();
                aes.Key=encryption;
                aes.Mode=CipherMode.CBC;
                aes.Padding=PaddingMode.PKCS7;
                return aes;
            }
            public string Seal(string name,string value)
            {
                using var aes=Cipher();
                aes.GenerateIV();
                using var encrypt=aes.CreateEncryptor();
                var raw=Utf8.GetBytes(value);
                var data=encrypt.TransformFinalBlock(raw,0,raw.Length);
                var bytes=new byte[16+data.Length+32];
                Buffer.BlockCopy(aes.IV,0,bytes,0,16);
                Buffer.BlockCopy(data,0,bytes,16,data.Length);
                Buffer.BlockCopy(Tag(name,bytes,bytes.Length-32),0,bytes,bytes.Length-32,32);
                return Prefix+Convert.ToBase64String(bytes);
            }
            public string Open(string name,string value)
            {
                if(!value.StartsWith(Prefix,StringComparison.Ordinal))throw new IOException("Unrecognized local record.");
                var bytes=Convert.FromBase64String(value.Substring(Prefix.Length));
                if(bytes.Length<64||bytes.Length%16!=0)throw new IOException("Damaged local record.");
                int end=bytes.Length-32;
                var tag=Tag(name,bytes,end);
                int different=0;
                for(int i=0;i<tag.Length;i++)different|=tag[i]^bytes[end+i];
                if(different!=0)throw new IOException("Local record authentication failed.");
                using var aes=Cipher();
                aes.IV=bytes.Take(16).ToArray();
                using var decrypt=aes.CreateDecryptor();
                return Utf8.GetString(decrypt.TransformFinalBlock(bytes,16,end-16));
            }
        }
    }
}
