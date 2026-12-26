using ForeverNote.Core.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Threading.Tasks;

namespace ForeverNote.Core.Data.Postgres
{
    /// <summary>
    /// PostgreSQL repository. Entities are always returned detached: services cache them across requests,
    /// so nothing may stay attached to the context after a call.
    /// </summary>
    public class EfRepository<T> : IRepository<T> where T : BaseEntity
    {
        private readonly ForeverNoteDbContext _context;

        //table behind GenericAttributeBaseEntity, which has none of its own
        private IEntityType _attributeOwner;

        public EfRepository(ForeverNoteDbContext context)
        {
            _context = context;
        }

        #region Utilities

        private DbSet<T> Set => _context.Set<T>();

        /// <summary>
        /// The entities to change, tracked
        /// </summary>
        private async Task<List<BaseEntity>> Tracked(string id)
        {
            if (typeof(T) == typeof(GenericAttributeBaseEntity))
            {
                if (string.IsNullOrEmpty(id))
                    throw new ArgumentNullException(nameof(id));
                var owner = _attributeOwner ?? throw new InvalidOperationException("Call SetCollection first.");
                var found = await _context.FindAsync(owner.ClrType, id);
                return found == null ? [] : [(BaseEntity)found];
            }

            var query = Set.AsTracking();
            if (!string.IsNullOrEmpty(id))
                query = query.Where(x => x.Id == id);
            return (await query.ToListAsync()).Cast<BaseEntity>().ToList();
        }

        private async Task Save()
        {
            try
            {
                _ = await _context.SaveChangesAsync();
            }
            finally
            {
                _context.ChangeTracker.Clear();
            }
        }

        private void SaveNow()
        {
            try
            {
                _ = _context.SaveChanges();
            }
            finally
            {
                _context.ChangeTracker.Clear();
            }
        }

        private static string GetName(LambdaExpression expression)
        {
            var body = expression.Body is UnaryExpression unary ? unary.Operand : expression.Body;
            return body is MemberExpression { Expression: ParameterExpression } member
                ? member.Member.Name
                : throw new NotSupportedException($"'{expression}' is not a property of {typeof(T).Name}.");
        }

        private static PropertyInfo GetProperty(object entity, string name)
        {
            return entity.GetType().GetProperty(name)
                ?? throw new NotSupportedException($"{entity.GetType().Name} has no property '{name}'.");
        }

        /// <summary>
        /// Change a list property. The change returns true when it modified the list.
        /// </summary>
        private async Task ChangeList<U>(string id, LambdaExpression field, Func<List<U>, bool> change)
        {
            foreach (var entity in await Tracked(id))
            {
                var property = GetProperty(entity, GetName(field));
                var list = ((IEnumerable<U>)property.GetValue(entity))?.ToList() ?? [];
                if (change(list))
                    property.SetValue(entity, list);
            }
            await Save();
        }

        private static bool ReplaceFirst<U>(List<U> list, Func<U, bool> match, U value)
        {
            var index = list.FindIndex(x => match(x));
            if (index < 0)
                return false;
            list[index] = value;
            return true;
        }

        #endregion

        #region Read

        public virtual IQueryable<T> Table => Set.AsNoTracking();

        public virtual IQueryable<T> TableCollection(string collectionName)
        {
            return collectionName == typeof(T).Name
                ? Table
                : throw new NotSupportedException($"{typeof(T).Name} is only stored in its own table.");
        }

        /// <summary>
        /// Choose whose generic attributes to work on. Only for GenericAttributeBaseEntity.
        /// </summary>
        public bool SetCollection(string collectionName)
        {
            if (typeof(T) != typeof(GenericAttributeBaseEntity))
                return collectionName == typeof(T).Name;

            _attributeOwner = _context.Model.GetEntityTypes().Single(x => x.ClrType.Name == collectionName);
            return true;
        }

        public virtual T GetById(string id)
        {
            return GetByIdAsync(id).GetAwaiter().GetResult();
        }

        public virtual async Task<T> GetByIdAsync(string id)
        {
            if (string.IsNullOrEmpty(id))
                return null;

            if (typeof(T) != typeof(GenericAttributeBaseEntity))
                return await Table.FirstOrDefaultAsync(x => x.Id == id);

            var owner = (await Tracked(id)).FirstOrDefault();
            _context.ChangeTracker.Clear();
            return owner == null
                ? null
                : (T)(BaseEntity)new GenericAttributeBaseEntity { Id = owner.Id, GenericAttributes = owner.GenericAttributes };
        }

        public virtual Task<List<T>> GetAllAsync() => Table.ToListAsync();

        #endregion

        #region Insert

        public virtual T Insert(T entity)
        {
            _ = Set.Add(entity);
            SaveNow();
            return entity;
        }

        public virtual async Task<T> InsertAsync(T entity)
        {
            _ = Set.Add(entity);
            await Save();
            return entity;
        }

        public virtual void Insert(IEnumerable<T> entities)
        {
            Set.AddRange(entities);
            SaveNow();
        }

        public virtual async Task<IEnumerable<T>> InsertAsync(IEnumerable<T> entities)
        {
            await InsertManyAsync(entities);
            return entities;
        }

        public virtual Task InsertManyAsync(IEnumerable<T> entities)
        {
            Set.AddRange(entities);
            return Save();
        }

        #endregion

        #region Update

        public virtual T Update(T entity)
        {
            Update([entity]);
            return entity;
        }

        public virtual async Task<T> UpdateAsync(T entity)
        {
            _ = await UpdateAsync([entity]);
            return entity;
        }

        public virtual void Update(IEnumerable<T> entities)
        {
            Set.UpdateRange(entities);
            SaveNow();
        }

        public virtual async Task<IEnumerable<T>> UpdateAsync(IEnumerable<T> entities)
        {
            Set.UpdateRange(entities);
            await Save();
            return entities;
        }

        public virtual async Task UpdateField<U>(string id, Expression<Func<T, U>> expression, U value)
        {
            if (string.IsNullOrEmpty(id))
                throw new ArgumentNullException(nameof(id));

            foreach (var entity in await Tracked(id))
                GetProperty(entity, GetName(expression)).SetValue(entity, value);
            await Save();
        }

        public virtual async Task IncField<U>(string id, Expression<Func<T, U>> expression, U value)
        {
            if (string.IsNullOrEmpty(id))
                throw new ArgumentNullException(nameof(id));

            foreach (var entity in await Tracked(id))
            {
                var property = GetProperty(entity, GetName(expression));
                property.SetValue(entity, (U)((dynamic)property.GetValue(entity) + (dynamic)value));
            }
            await Save();
        }

        public virtual async Task UpdateOneAsync(Expression<Func<T, bool>> filterexpression, UpdateBuilder<T> updateBuilder)
        {
            Apply(await Set.AsTracking().Where(filterexpression).OrderBy(x => x.Id).Take(1).ToListAsync(), updateBuilder);
            await Save();
        }

        public virtual async Task UpdateManyAsync(Expression<Func<T, bool>> filterexpression, UpdateBuilder<T> updateBuilder)
        {
            Apply(await Set.AsTracking().Where(filterexpression).ToListAsync(), updateBuilder);
            await Save();
        }

        private static void Apply(List<T> entities, UpdateBuilder<T> updateBuilder)
        {
            foreach (var entity in entities)
                foreach (var field in updateBuilder.ExpressionFields)
                    GetProperty(entity, GetName(field.Expression)).SetValue(entity, field.Value);
        }

        #endregion

        #region Update lists

        public virtual Task AddToSet<U>(string id, Expression<Func<T, IEnumerable<U>>> field, U value)
        {
            if (string.IsNullOrEmpty(id))
                throw new ArgumentNullException(nameof(id));

            return ChangeList<U>(id, field, list =>
            {
                if (list.Contains(value))
                    return false;
                list.Add(value);
                return true;
            });
        }

        public virtual Task UpdateToSet<U, Z>(string id, Expression<Func<T, IEnumerable<U>>> field, Expression<Func<U, Z>> elemFieldMatch, Z elemMatch, U value)
        {
            var key = elemFieldMatch.Compile();
            return ChangeList<U>(id, field, list => ReplaceFirst(list, x => Equals(key(x), elemMatch), value));
        }

        public virtual Task UpdateToSet<U>(string id, Expression<Func<T, IEnumerable<U>>> field, Expression<Func<U, bool>> elemFieldMatch, U value)
        {
            var match = elemFieldMatch.Compile();
            return ChangeList<U>(id, field, list => ReplaceFirst(list, match, value));
        }

        public virtual Task UpdateToSet<U>(Expression<Func<T, IEnumerable<U>>> field, U elemFieldMatch, U value)
        {
            return ChangeList<U>(null, field, list => ReplaceFirst(list, x => Equals(x, elemFieldMatch), value));
        }

        public virtual Task PullFilter<U, Z>(string id, Expression<Func<T, IEnumerable<U>>> field, Expression<Func<U, Z>> elemFieldMatch, Z elemMatch)
        {
            var key = elemFieldMatch.Compile();
            return ChangeList<U>(id, field, list => list.RemoveAll(x => Equals(key(x), elemMatch)) > 0);
        }

        public virtual Task PullFilter<U>(string id, Expression<Func<T, IEnumerable<U>>> field, Expression<Func<U, bool>> elemFieldMatch)
        {
            if (string.IsNullOrEmpty(id))
                throw new ArgumentNullException(nameof(id));

            var match = elemFieldMatch.Compile();
            return ChangeList<U>(id, field, list => list.RemoveAll(x => match(x)) > 0);
        }

        public virtual Task Pull(string id, Expression<Func<T, IEnumerable<string>>> field, string element)
        {
            return ChangeList<string>(id, field, list => list.RemoveAll(x => x == element) > 0);
        }

        #endregion

        #region Delete

        public virtual void Delete(T entity)
        {
            _ = Set.Where(x => x.Id == entity.Id).ExecuteDelete();
        }

        public virtual async Task<T> DeleteAsync(T entity)
        {
            _ = await Set.Where(x => x.Id == entity.Id).ExecuteDeleteAsync();
            return entity;
        }

        public virtual void Delete(IEnumerable<T> entities)
        {
            var ids = entities.Select(x => x.Id).ToList();
            _ = Set.Where(x => ids.Contains(x.Id)).ExecuteDelete();
        }

        public virtual async Task<IEnumerable<T>> DeleteAsync(IEnumerable<T> entities)
        {
            var ids = entities.Select(x => x.Id).ToList();
            _ = await Set.Where(x => ids.Contains(x.Id)).ExecuteDeleteAsync();
            return entities;
        }

        public virtual Task DeleteManyAsync(Expression<Func<T, bool>> filterexpression)
        {
            return Set.Where(filterexpression).ExecuteDeleteAsync();
        }

        public Task ClearAsync() => Set.ExecuteDeleteAsync();

        #endregion
    }
}
