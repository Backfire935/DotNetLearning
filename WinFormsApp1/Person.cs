using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WinFormsApp1
{
    public class Person
    {
        public int Age {get;set;}
        public string Name { get; set; }
        public string Sex { get; set; }
        public Person()
        {
            Age = 0;
            Name = "";
        }

        public Person(string name, int age)
        {
            Age = age;
            Name = name;
        }
    }
}
