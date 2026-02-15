using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WinFormsApp1.Reflection
{
    public class ReflectionDAL<T>
    {
        private int ID {get; set;}
        private string FuncName {get; set;}

        public List<T> GetList()
        {
            Type type = typeof(T);
            var instanceType = (T)Activator.CreateInstance(type);
            List<T> tempList = new List<T>();
            tempList.Add(instanceType);
            return tempList;
        }
    }
}
