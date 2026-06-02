using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace NSDL_Protean_DNF.Models
{
    public class ImportFileStatus
    {
        public string FileName { get; set; }
        public string Action { get; set; }
        public string Status { get; set; }
        public int Count { get; set; }
    }
}
