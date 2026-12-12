using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ComputerScan.Client.Services
{
    public sealed class EnvConfig
    {
        public string SmbPath { get; set; }
        public string SmbUser { get; set; }
        public string SmbPassword { get; set; }
        public string ServerHost { get; set; }
        public string ServerPort { get; set; }

        public static EnvConfig Load(string baseDir)
        {
            var cfg = new EnvConfig();
            var path = Path.Combine(baseDir, ".env");
            if (!File.Exists(path))
                path = Path.Combine(baseDir, ".env.example");
            if (!File.Exists(path)) return cfg;

            foreach (var line in File.ReadAllLines(path, Encoding.UTF8))
            {
                var t = line.Trim();
                if (t.Length == 0 || t.StartsWith("#")) continue;
                var eq = t.IndexOf('=');
                if (eq <= 0) continue;
                var key = t.Substring(0, eq).Trim();
                var val = t.Substring(eq + 1).Trim();
                switch (key.ToUpperInvariant())
                {
                    case "SMB_PATH": cfg.SmbPath = val; break;
                    case "SMB_USER": cfg.SmbUser = val; break;
                    case "SMB_PASSWORD": cfg.SmbPassword = val; break;
                    case "SERVER_HOST": cfg.ServerHost = val; break;
                    case "SERVER_PORT": cfg.ServerPort = val; break;
                }
            }
            return cfg;
        }
    }
}